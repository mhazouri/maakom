using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Maakom.Integrations.Mock;

public class MockServicesOptions
{
    public string BaseUrl { get; set; } = "http://mock-services:8090";
    public string ApiKey { get; set; } = "";
    public int TimeoutSeconds { get; set; } = 10;
}

/// <summary>
/// Shared HTTP transport for the demonstration adapters. Maps responses to integration outcomes:
/// 2xx → Success, 409/422 → Rejected (business refusal), 400/401/403/404 → PermanentFailure, 408/429/5xx/timeouts → TemporaryFailure.
/// Every call carries the idempotency key and correlation id so retries never duplicate the external effect.
/// </summary>
public class MockServicesClient
{
    public const string HttpClientName = "maakom-mock-services";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly IHttpClientFactory _factory;
    private readonly MockServicesOptions _options;
    private readonly ILogger<MockServicesClient> _logger;

    public MockServicesClient(IHttpClientFactory factory, IOptions<MockServicesOptions> options, ILogger<MockServicesClient> logger)
    {
        _factory = factory;
        _options = options.Value;
        _logger = logger;
    }

    public HttpClient CreateClient()
    {
        var client = _factory.CreateClient(HttpClientName);
        client.BaseAddress ??= new Uri(_options.BaseUrl.TrimEnd('/') + "/");
        client.Timeout = TimeSpan.FromSeconds(Math.Max(1, _options.TimeoutSeconds));
        if (!string.IsNullOrEmpty(_options.ApiKey)) client.DefaultRequestHeaders.TryAddWithoutValidation("X-Api-Key", _options.ApiKey);
        return client;
    }

    public async Task<IntegrationResult<T>> SendAsync<T>(HttpMethod method, string path, object? payload, IntegrationContext? context, Func<JsonElement, T> map, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            using var request = new HttpRequestMessage(method, path.TrimStart('/'));
            if (payload is not null) request.Content = JsonContent.Create(payload, options: Json);
            if (context is not null)
            {
                request.Headers.TryAddWithoutValidation(WebhookSignature.IdempotencyHeader, context.IdempotencyKey);
                request.Headers.TryAddWithoutValidation(WebhookSignature.CorrelationHeader, context.CorrelationId);
            }
            using var response = await CreateClient().SendAsync(request, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            sw.Stop();
            var status = (int)response.StatusCode;
            JsonElement root = default;
            if (!string.IsNullOrWhiteSpace(body) && body.TrimStart().StartsWith('{') || body.TrimStart().StartsWith('['))
            {
                root = JsonDocument.Parse(body).RootElement.Clone();
            }
            string? Prop(string name) => root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

            if (response.IsSuccessStatusCode)
            {
                var value = map(root);
                return new IntegrationResult<T>(IntegrationOutcome.Success, value, Prop("externalReference") ?? Prop("messageId") ?? Prop("transactionId"), null, status, sw.ElapsedMilliseconds);
            }
            var error = Prop("error") ?? Prop("message") ?? $"HTTP {status}";
            var outcome = response.StatusCode switch
            {
                HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity => IntegrationOutcome.Rejected,
                HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests => IntegrationOutcome.TemporaryFailure,
                _ when status >= 500 => IntegrationOutcome.TemporaryFailure,
                _ => IntegrationOutcome.PermanentFailure
            };
            return new IntegrationResult<T>(outcome, default, null, error, status, sw.ElapsedMilliseconds);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or TimeoutException)
        {
            sw.Stop();
            _logger.LogWarning("Mock service call {Method} {Path} failed transiently: {Error}", method, path, ex.Message);
            return new IntegrationResult<T>(IntegrationOutcome.TemporaryFailure, default, null, ex.Message, null, sw.ElapsedMilliseconds);
        }
    }

    public static InsuranceReferralAccepted Accepted(JsonElement e) =>
        new(e.ValueKind == JsonValueKind.Object && e.TryGetProperty("externalReference", out var r) ? r.GetString() ?? "" : "");
}

public class MockInsuranceAdapter : IInsuranceEligibilityProvider, IInsuranceCaseProvider
{
    private readonly MockServicesClient _http;
    public MockInsuranceAdapter(MockServicesClient http) => _http = http;

    public Task<IntegrationResult<EligibilityResponse>> CheckEligibilityAsync(EligibilityRequest request, IntegrationContext context, CancellationToken ct = default) =>
        _http.SendAsync(HttpMethod.Post, $"api/insurers/{request.InsurerCode}/eligibility", request, context,
            e => new EligibilityResponse(e.GetProperty("decision").GetString() ?? "Review", e.TryGetProperty("reason", out var r) ? r.GetString() : null, request.PolicyNumber), ct);

    public Task<IntegrationResult<InsuranceReferralAccepted>> NotifyCoverageActivatedAsync(CoverageNotice notice, IntegrationContext context, CancellationToken ct = default) =>
        _http.SendAsync(HttpMethod.Post, $"api/insurers/{notice.InsurerCode}/coverages", notice, context, MockServicesClient.Accepted, ct);

    public Task<IntegrationResult<InsuranceReferralAccepted>> ReferCaseAsync(InsuranceReferralRequest request, IntegrationContext context, CancellationToken ct = default) =>
        _http.SendAsync(HttpMethod.Post, $"api/insurers/{request.InsurerCode}/referrals", request, context, MockServicesClient.Accepted, ct);

    public Task<IntegrationResult<InsuranceReferralAccepted>> RequestGopAsync(GopRequestMessage request, IntegrationContext context, CancellationToken ct = default) =>
        _http.SendAsync(HttpMethod.Post, $"api/insurers/{request.InsurerCode}/gop-requests", request, context, MockServicesClient.Accepted, ct);
}

public class MockAssistanceAdapter : IInternationalAssistanceProvider
{
    private readonly MockServicesClient _http;
    public MockAssistanceAdapter(MockServicesClient http) => _http = http;

    public Task<IntegrationResult<InsuranceReferralAccepted>> AssignCaseAsync(AssistanceAssignmentRequest request, IntegrationContext context, CancellationToken ct = default) =>
        _http.SendAsync(HttpMethod.Post, $"api/assistance/{request.ProviderCode}/assignments", request, context, MockServicesClient.Accepted, ct);
}

public class MockHospitalAdapter : IHospitalDirectoryProvider, IGuaranteeOfPaymentProvider
{
    private readonly MockServicesClient _http;
    public MockHospitalAdapter(MockServicesClient http) => _http = http;

    public Task<IntegrationResult<InsuranceReferralAccepted>> RequestAdmissionAsync(HospitalAdmissionRequest request, IntegrationContext context, CancellationToken ct = default) =>
        _http.SendAsync(HttpMethod.Post, $"api/hospitals/{request.HospitalCode}/admission-requests", request, context, MockServicesClient.Accepted, ct);

    public Task<IntegrationResult<InsuranceReferralAccepted>> TransmitAsync(GopTransmission gop, IntegrationContext context, CancellationToken ct = default) =>
        _http.SendAsync(HttpMethod.Post, $"api/hospitals/{gop.HospitalCode}/guarantees", gop, context, MockServicesClient.Accepted, ct);
}

public class MockEvacuationAdapter : IMedicalEvacuationProvider
{
    private readonly MockServicesClient _http;
    public MockEvacuationAdapter(MockServicesClient http) => _http = http;

    public Task<IntegrationResult<InsuranceReferralAccepted>> RequestAsync(EvacuationProviderRequest request, IntegrationContext context, CancellationToken ct = default) =>
        _http.SendAsync(HttpMethod.Post, $"api/evacuation/{request.ProviderCode}/requests", request, context, MockServicesClient.Accepted, ct);
}

public abstract class MockMessageChannelAdapter : IMessageChannelProvider
{
    private readonly MockServicesClient _http;
    protected MockMessageChannelAdapter(MockServicesClient http) => _http = http;
    public abstract string Channel { get; }

    public Task<IntegrationResult<MessageAccepted>> SendAsync(OutboundMessage message, IntegrationContext context, CancellationToken ct = default) =>
        _http.SendAsync(HttpMethod.Post, $"api/gateways/{Channel.ToLowerInvariant()}/messages", new
        {
            // The simulated gateway only receives the masked recipient: real numbers/addresses never leave the platform in the demo.
            recipient = message.Metadata is not null && message.Metadata.TryGetValue("masked", out var masked) ? masked : "masked",
            subject = message.Subject,
            body = message.Body,
            language = message.Language,
            template = message.Metadata is not null && message.Metadata.TryGetValue("template", out var tpl) ? tpl : null
        }, context, e => new MessageAccepted(e.TryGetProperty("messageId", out var id) ? id.GetString() ?? "" : ""), ct);
}

public class MockSmsAdapter : MockMessageChannelAdapter, ISmsProvider { public MockSmsAdapter(MockServicesClient h) : base(h) { } public override string Channel => "Sms"; }
public class MockWhatsAppAdapter : MockMessageChannelAdapter, IWhatsAppProvider { public MockWhatsAppAdapter(MockServicesClient h) : base(h) { } public override string Channel => "WhatsApp"; }
public class MockEmailAdapter : MockMessageChannelAdapter, IEmailProvider { public MockEmailAdapter(MockServicesClient h) : base(h) { } public override string Channel => "Email"; }
public class MockPushAdapter : MockMessageChannelAdapter, IPushNotificationProvider { public MockPushAdapter(MockServicesClient h) : base(h) { } public override string Channel => "Push"; }

public class MockIdentityAdapter : IIdentityVerificationProvider
{
    private readonly MockServicesClient _http;
    public MockIdentityAdapter(MockServicesClient http) => _http = http;
    public string ProviderName => "Nafath (simulated)";

    public Task<IntegrationResult<IdentityVerificationStart>> StartAsync(string nationalId, IntegrationContext context, CancellationToken ct = default) =>
        _http.SendAsync(HttpMethod.Post, "api/identity/nafath/transactions", new { nationalId }, context, e => new IdentityVerificationStart(
            e.GetProperty("transactionId").GetString()!, e.GetProperty("displayCode").GetString()!, e.GetProperty("expiresAtUtc").GetDateTime()), ct);

    public Task<IntegrationResult<IdentityVerificationStatus>> GetStatusAsync(string transactionId, IntegrationContext context, CancellationToken ct = default) =>
        _http.SendAsync(HttpMethod.Get, $"api/identity/nafath/transactions/{Uri.EscapeDataString(transactionId)}", null, context, e => new IdentityVerificationStatus(
            transactionId, Enum.Parse<IdentityVerificationState>(e.GetProperty("state").GetString()!, true), e.GetProperty("nationalId").GetString()!), ct);
}

public class MockBorderCrossingAdapter : IBorderCrossingProvider
{
    private readonly MockServicesClient _http;
    public MockBorderCrossingAdapter(MockServicesClient http) => _http = http;
    public string ProviderName => "Border control (simulated)";

    public Task<IntegrationResult<IReadOnlyList<BorderCrossingNotification>>> FetchSinceAsync(DateTime sinceUtc, IntegrationContext context, CancellationToken ct = default) =>
        _http.SendAsync<IReadOnlyList<BorderCrossingNotification>>(HttpMethod.Get, $"api/border/events?since={Uri.EscapeDataString(sinceUtc.ToString("O"))}", null, context,
            e => e.Deserialize<List<BorderCrossingNotification>>(new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? new(), ct);
}

/// <summary>Control plane of the integration simulator.</summary>
public class MockExternalSystemSimulator : IExternalSystemSimulator
{
    private readonly MockServicesClient _http;
    public MockExternalSystemSimulator(MockServicesClient http) => _http = http;

    public async Task<(bool Ok, string? Error)> PingAsync(CancellationToken ct = default)
    {
        var r = await _http.SendAsync(HttpMethod.Get, "health", null, null, _ => true, ct);
        return (r.IsSuccess, r.Error);
    }

    public async Task<IReadOnlyList<SimulatedProviderBehavior>> GetBehaviorsAsync(CancellationToken ct = default)
    {
        var r = await _http.SendAsync(HttpMethod.Get, "api/control/behaviors", null, null,
            e => e.Deserialize<List<SimulatedProviderBehavior>>(new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? new(), ct);
        return r.Value ?? new List<SimulatedProviderBehavior>();
    }

    public async Task SetBehaviorAsync(SimulatedProviderBehavior behavior, CancellationToken ct = default)
    {
        var r = await _http.SendAsync(HttpMethod.Put, "api/control/behaviors", behavior, null, _ => true, ct);
        EnsureOk(r);
    }

    public async Task<IReadOnlyList<int>> EmitBorderEventAsync(BorderCrossingNotification notification, int deliveryCount, CancellationToken ct = default)
    {
        var r = await _http.SendAsync(HttpMethod.Post, "api/control/border/emit", new { notification, deliveryCount }, null,
            e => e.TryGetProperty("statuses", out var s) ? s.EnumerateArray().Select(x => x.GetInt32()).ToList() : new List<int>(), ct);
        EnsureOk(r);
        return r.Value!;
    }

    public async Task<int> EmitWebhookAsync(string kind, string code, SimulatedWebhookEvent e, CancellationToken ct = default)
    {
        var r = await _http.SendAsync(HttpMethod.Post, $"api/control/{kind}/{code}/emit", e, null, x => x.TryGetProperty("status", out var s) ? s.GetInt32() : 0, ct);
        EnsureOk(r);
        if (r.Value is >= 400) throw new InvalidOperationException($"The platform rejected the simulated {kind} webhook (HTTP {r.Value}).");
        return r.Value;
    }

    public async Task ApproveIdentityAsync(string transactionId, CancellationToken ct = default)
    {
        var r = await _http.SendAsync(HttpMethod.Post, $"api/identity/nafath/transactions/{Uri.EscapeDataString(transactionId)}/approve", null, null, _ => true, ct);
        EnsureOk(r);
    }

    private static void EnsureOk<T>(IntegrationResult<T> r)
    {
        if (!r.IsSuccess) throw new InvalidOperationException($"Integration simulator unavailable: {r.Error}");
    }
}

/// <summary>
/// Crash-detection capability model. Reflects documented platform realities: iOS requires Apple's SafetyKit entitlement
/// (approval by Apple) and the device must support Crash Detection; Android has no universal public crash-detection API
/// (some OEM/Google services expose features, not a standard third-party API); browsers have none.
/// Only simulated signals are accepted in this MVP.
/// </summary>
public class SimulatedCrashDetectionProvider : ICrashDetectionProvider
{
    public CrashDetectionCapability GetCapability(string platform) => platform.ToLowerInvariant() switch
    {
        "ios" => new("iOS", false, true,
            "Apple SafetyKit SACrashDetectionManager – requires the com.apple.developer.severe-vehicular-crash-event entitlement granted by Apple (Crash Detection Entitlement Request), a device that supports Crash Detection (isAvailable) and the user's authorization",
            "Not enabled in this demonstration build: the entitlement has not been requested from Apple. Only supported iPhone / Apple Watch models detect severe car crashes."),
        "android" => new("Android", false, false,
            "None for third-party apps – Car Crash Detection is a feature of Google's Personal Safety app on supported Pixel devices",
            "No documented public crash-detection API exists for third-party Android apps; an accelerometer heuristic is NOT used or claimed."),
        _ => new("Web", false, false, "None", "Browsers provide no crash-detection capability. Use the integration simulator to generate a signal.")
    };

    public bool IsAcceptable(CrashSignal signal, out string? reason)
    {
        reason = null;
        if (!string.Equals(signal.Source, "Simulator", StringComparison.OrdinalIgnoreCase))
        {
            reason = "Only simulated crash signals are accepted in the MVP.";
            return false;
        }
        if (signal.Latitude is < -90 or > 90 || signal.Longitude is < -180 or > 180)
        {
            reason = "Invalid coordinates.";
            return false;
        }
        return true;
    }
}

public static class MockIntegrationServiceCollectionExtensions
{
    public static IServiceCollection AddMaakomMockIntegrations(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<MockServicesOptions>(configuration.GetSection("MockServices"));
        services.AddHttpClient(MockServicesClient.HttpClientName);
        services.AddTransient<MockServicesClient>();
        services.AddTransient<MockInsuranceAdapter>();
        services.AddTransient<IInsuranceEligibilityProvider>(sp => sp.GetRequiredService<MockInsuranceAdapter>());
        services.AddTransient<IInsuranceCaseProvider>(sp => sp.GetRequiredService<MockInsuranceAdapter>());
        services.AddTransient<IInternationalAssistanceProvider, MockAssistanceAdapter>();
        services.AddTransient<MockHospitalAdapter>();
        services.AddTransient<IHospitalDirectoryProvider>(sp => sp.GetRequiredService<MockHospitalAdapter>());
        services.AddTransient<IGuaranteeOfPaymentProvider>(sp => sp.GetRequiredService<MockHospitalAdapter>());
        services.AddTransient<IMedicalEvacuationProvider, MockEvacuationAdapter>();
        services.AddTransient<ISmsProvider, MockSmsAdapter>();
        services.AddTransient<IWhatsAppProvider, MockWhatsAppAdapter>();
        services.AddTransient<IEmailProvider, MockEmailAdapter>();
        services.AddTransient<IPushNotificationProvider, MockPushAdapter>();
        services.AddTransient<IMessageChannelProvider>(sp => sp.GetRequiredService<ISmsProvider>());
        services.AddTransient<IMessageChannelProvider>(sp => sp.GetRequiredService<IWhatsAppProvider>());
        services.AddTransient<IMessageChannelProvider>(sp => sp.GetRequiredService<IEmailProvider>());
        services.AddTransient<IMessageChannelProvider>(sp => sp.GetRequiredService<IPushNotificationProvider>());
        services.AddTransient<IIdentityVerificationProvider, MockIdentityAdapter>();
        services.AddTransient<IBorderCrossingProvider, MockBorderCrossingAdapter>();
        services.AddTransient<IExternalSystemSimulator, MockExternalSystemSimulator>();
        services.AddSingleton<ICrashDetectionProvider, SimulatedCrashDetectionProvider>();
        return services;
    }
}
