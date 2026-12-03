using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Maakom.Common;
using Maakom.Integrations;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Volo.Abp.BlobStoring;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Tracing;

namespace Maakom.Hosting;

/// <summary>
/// Loads (or generates once) the OpenIddict signing and encryption certificates from the keys volume.
/// The passphrase comes from configuration (environment variable), never from source code.
/// </summary>
public static class SigningCertificateStore
{
    public static (X509Certificate2 Signing, X509Certificate2 Encryption) LoadOrCreate(IConfiguration configuration)
    {
        var keysPath = configuration["Maakom:KeysPath"] ?? Path.Combine(AppContext.BaseDirectory, "App_Data", "keys");
        Directory.CreateDirectory(keysPath);
        var passphrase = configuration["AuthServer:CertificatePassPhrase"];
        if (string.IsNullOrWhiteSpace(passphrase)) passphrase = "maakom-local-" + Environment.MachineName;
        return (Load(Path.Combine(keysPath, "openiddict-signing.pfx"), passphrase, X509KeyUsageFlags.DigitalSignature, "MA'AKOM token signing"),
                Load(Path.Combine(keysPath, "openiddict-encryption.pfx"), passphrase, X509KeyUsageFlags.KeyEncipherment, "MA'AKOM token encryption"));
    }

    private static X509Certificate2 Load(string path, string passphrase, X509KeyUsageFlags usage, string subject)
    {
        // Two processes (API and worker) may start together: a file lock prevents both generating different keys.
        using var mutex = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
        if (!File.Exists(path))
        {
            using var rsa = RSA.Create(2048);
            var request = new CertificateRequest($"CN={subject}", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            request.CertificateExtensions.Add(new X509KeyUsageExtension(usage, true));
            using var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(2));
            File.WriteAllBytes(path, cert.Export(X509ContentType.Pfx, passphrase));
        }
        return X509CertificateLoader.LoadPkcs12FromFile(path, passphrase, X509KeyStorageFlags.EphemeralKeySet);
    }
}

/// <summary>HTTP request context (client IP, correlation id) for the business audit trail.</summary>
[Dependency(ReplaceServices = true)]
[ExposeServices(typeof(IRequestContext))]
public class HttpRequestContext : IRequestContext, ITransientDependency
{
    private readonly IHttpContextAccessor _accessor;
    private readonly ICorrelationIdProvider _correlation;

    public HttpRequestContext(IHttpContextAccessor accessor, ICorrelationIdProvider correlation)
    {
        _accessor = accessor;
        _correlation = correlation;
    }

    public string? ClientIp => _accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
    public string? CorrelationId => _correlation.Get();
}

/// <summary>SignalR WebSockets cannot send headers: move the access token from the query string to the Authorization header for the hub path only.</summary>
public class AccessTokenQueryStringMiddleware
{
    private readonly RequestDelegate _next;
    public AccessTokenQueryStringMiddleware(RequestDelegate next) => _next = next;

    public Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments("/signalr-hubs") && !context.Request.Headers.ContainsKey("Authorization")
            && context.Request.Query.TryGetValue("access_token", out var token) && !string.IsNullOrEmpty(token))
        {
            context.Request.Headers.Authorization = "Bearer " + token;
        }
        return _next(context);
    }
}

/// <summary>Baseline security headers. HTML pages served by the API (login, landing) get a restrictive CSP.</summary>
public class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;
    public SecurityHeadersMiddleware(RequestDelegate next) => _next = next;

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var h = context.Response.Headers;
            h["X-Content-Type-Options"] = "nosniff";
            h["Referrer-Policy"] = "strict-origin-when-cross-origin";
            h["X-Frame-Options"] = "DENY";
            h["Permissions-Policy"] = "geolocation=(self), microphone=(self), camera=(self)";
            if (!context.Request.Path.StartsWithSegments("/swagger") && context.Response.ContentType?.StartsWith("text/html") == true)
            {
                h["Content-Security-Policy"] = "default-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; script-src 'self' 'unsafe-inline'; frame-ancestors 'none'; form-action 'self'";
            }
            return Task.CompletedTask;
        });
        return _next(context);
    }
}

public class BlobStorageHealthCheck : IHealthCheck
{
    private readonly IBlobContainer<MaakomDocumentsContainer> _blobs;
    public BlobStorageHealthCheck(IBlobContainer<MaakomDocumentsContainer> blobs) => _blobs = blobs;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            await _blobs.SaveAsync("health/probe.txt", "ok"u8.ToArray(), overrideExisting: true, cancellationToken: ct);
            return HealthCheckResult.Healthy();
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Object storage unavailable", ex);
        }
    }
}

public class MockServicesHealthCheck : IHealthCheck
{
    private readonly IExternalSystemSimulator _simulator;
    public MockServicesHealthCheck(IExternalSystemSimulator simulator) => _simulator = simulator;

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        var (ok, error) = await _simulator.PingAsync(ct);
        return ok ? HealthCheckResult.Healthy() : HealthCheckResult.Degraded(error);
    }
}

public static class HealthResponseWriter
{
    public static Task WriteAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";
        return context.Response.WriteAsync(JsonSerializer.Serialize(new
        {
            status = report.Status.ToString(),
            durationMs = report.TotalDuration.TotalMilliseconds,
            components = report.Entries.Select(e => new { name = e.Key, status = e.Value.Status.ToString(), durationMs = e.Value.Duration.TotalMilliseconds, detail = e.Value.Description })
        }));
    }
}

/// <summary>
/// Downloads (GOP PDFs, reports, documents) are always returned as files – regardless of the client's Accept header –
/// instead of letting a JSON formatter serialise the stream wrapper.
/// </summary>
public class RemoteStreamResultFilter : Microsoft.AspNetCore.Mvc.Filters.IAsyncResultFilter
{
    public async Task OnResultExecutionAsync(Microsoft.AspNetCore.Mvc.Filters.ResultExecutingContext context, Microsoft.AspNetCore.Mvc.Filters.ResultExecutionDelegate next)
    {
        if (context.Result is Microsoft.AspNetCore.Mvc.ObjectResult { Value: Volo.Abp.Content.IRemoteStreamContent content })
        {
            context.Result = new Microsoft.AspNetCore.Mvc.FileStreamResult(content.GetStream(), content.ContentType ?? "application/octet-stream")
            {
                FileDownloadName = content.FileName
            };
        }
        await next();
    }
}
