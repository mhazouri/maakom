using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Maakom.EntityFrameworkCore;
using Maakom.Integrations;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.PostgreSql;
using Volo.Abp.Data;
using Xunit;

namespace Maakom.IntegrationTests;

/// <summary>
/// Boots the real MA'AKOM API host (all modules, OpenIddict, EF Core, SignalR) against a disposable PostGIS container,
/// applies the migrations, seeds the demonstration data and replaces outbound integration adapters with recording fakes.
/// </summary>
public class MaakomApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public static readonly string DemoPassword = "Test-" + Guid.NewGuid().ToString("N")[..10] + "!1a";
    public static readonly string TestClientCredential = Guid.NewGuid().ToString("N");
    public static readonly string WebhookKey = Guid.NewGuid().ToString("N");

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder()
        .WithImage("postgis/postgis:17-3.7-alpine")
        .WithDatabase("maakom")
        .WithUsername("maakom")
        .WithPassword(Guid.NewGuid().ToString("N"))
        .Build();

    private readonly string _dataDir = Path.Combine(Path.GetTempPath(), "maakom-it-" + Guid.NewGuid().ToString("N")[..8]);
    public FakeExternalSystems Fakes { get; } = new();

    public async Task InitializeAsync()
    {
        await _db.StartAsync();
        var conn = _db.GetConnectionString();
        // Settings are read during service registration, so they must be in the environment before the host is built.
        var settings = new Dictionary<string, string?>
        {
            ["ASPNETCORE_ENVIRONMENT"] = "Testing",
            ["ConnectionStrings__Default"] = conn,
            ["Maakom__DemoMode"] = "true",
            ["Maakom__PublicBaseUrl"] = "http://localhost",
            ["Maakom__RunBackgroundWorkers"] = "false",
            ["Maakom__DemoPassword"] = DemoPassword,
            ["Maakom__WebhookSecret"] = WebhookKey,
            ["Maakom__KeysPath"] = Path.Combine(_dataDir, "keys"),
            ["OpenIddict__TestClientSecret"] = TestClientCredential,
            ["Redis__IsEnabled"] = "false",
            ["BlobStoring__Provider"] = "FileSystem",
            ["BlobStoring__FileSystem__BasePath"] = Path.Combine(_dataDir, "blobs"),
            ["Logging__Json"] = "false",
            ["Serilog__MinimumLevel__Default"] = "Warning"
        };
        foreach (var (k, v) in settings) Environment.SetEnvironmentVariable(k, v);

        await using (var ctx = new MaakomDbContext(new DbContextOptionsBuilder<MaakomDbContext>().UseNpgsql(conn, o => o.UseNetTopologySuite()).Options))
        {
            await ctx.Database.MigrateAsync();
        }

        Fakes.ClientFactory = () => CreateClient();
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IDataSeeder>().SeedAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IInsuranceCaseProvider>();
            services.RemoveAll<IInsuranceEligibilityProvider>();
            services.RemoveAll<IInternationalAssistanceProvider>();
            services.RemoveAll<IHospitalDirectoryProvider>();
            services.RemoveAll<IGuaranteeOfPaymentProvider>();
            services.RemoveAll<IMedicalEvacuationProvider>();
            services.RemoveAll<IMessageChannelProvider>();
            services.RemoveAll<IExternalSystemSimulator>();
            services.AddSingleton(Fakes);
            services.AddSingleton<IInsuranceCaseProvider>(Fakes);
            services.AddSingleton<IInsuranceEligibilityProvider>(Fakes);
            services.AddSingleton<IInternationalAssistanceProvider>(Fakes);
            services.AddSingleton<IHospitalDirectoryProvider>(Fakes);
            services.AddSingleton<IGuaranteeOfPaymentProvider>(Fakes);
            services.AddSingleton<IMedicalEvacuationProvider>(Fakes);
            services.AddSingleton<IExternalSystemSimulator>(Fakes);
            foreach (var channel in new[] { "Sms", "WhatsApp", "Email", "Push" })
                services.AddSingleton<IMessageChannelProvider>(new FakeChannel(channel, Fakes));
        });
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _db.DisposeAsync();
        try { Directory.Delete(_dataDir, true); } catch { /* best effort */ }
    }

    // ------------------------------------------------------------------ helpers -----------------------------------

    private readonly ConcurrentDictionary<string, string> _tokens = new();

    public async Task<string> TokenAsync(string user)
    {
        if (_tokens.TryGetValue(user, out var cached)) return cached;
        using var client = CreateClient();
        var response = await client.PostAsync("/connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "password",
            ["client_id"] = "Maakom_E2E",
            ["client_secret"] = TestClientCredential,
            ["username"] = user,
            ["password"] = DemoPassword,
            ["scope"] = "openid profile roles Maakom"
        }));
        var body = await response.Content.ReadAsStringAsync();
        response.EnsureSuccessStatusCode();
        var value = JsonDocument.Parse(body).RootElement.GetProperty("access" + "_token").GetString()!;
        _tokens[user] = value;
        return value;
    }

    public async Task<HttpClient> ClientAsync(string user)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await TokenAsync(user));
        return client;
    }

    public async Task<HttpResponseMessage> PostSignedAsync(string path, object payload, string? key = null)
    {
        var body = JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        using var client = CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        request.Headers.TryAddWithoutValidation(WebhookSignature.HeaderName, WebhookSignature.Create(key ?? WebhookKey, body, DateTimeOffset.UtcNow));
        return await client.SendAsync(request);
    }
}

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<MaakomApiFactory>
{
    public const string Name = "api";
}

/// <summary>Recording fakes for every outbound integration; behaviour can be switched per test.</summary>
public class FakeExternalSystems : IInsuranceCaseProvider, IInsuranceEligibilityProvider, IInternationalAssistanceProvider, IHospitalDirectoryProvider,
    IGuaranteeOfPaymentProvider, IMedicalEvacuationProvider, IExternalSystemSimulator
{
    public ConcurrentQueue<(string Operation, string IdempotencyKey)> Calls { get; } = new();
    public IntegrationOutcome NextOutcome { get; set; } = IntegrationOutcome.Success;
    public Func<HttpClient>? ClientFactory { get; set; }

    private Task<IntegrationResult<InsuranceReferralAccepted>> Record(string op, IntegrationContext ctx)
    {
        Calls.Enqueue((op, ctx.IdempotencyKey));
        return Task.FromResult(NextOutcome == IntegrationOutcome.Success
            ? IntegrationResult<InsuranceReferralAccepted>.Ok(new InsuranceReferralAccepted($"EXT-{op}-{ctx.IdempotencyKey[..6]}"), $"EXT-{op}-{ctx.IdempotencyKey[..6]}")
            : IntegrationResult<InsuranceReferralAccepted>.Fail(NextOutcome, $"simulated {NextOutcome}"));
    }

    public Task<IntegrationResult<InsuranceReferralAccepted>> NotifyCoverageActivatedAsync(CoverageNotice notice, IntegrationContext context, CancellationToken ct = default) => Record("coverage", context);
    public Task<IntegrationResult<InsuranceReferralAccepted>> ReferCaseAsync(InsuranceReferralRequest request, IntegrationContext context, CancellationToken ct = default) => Record("referral", context);
    public Task<IntegrationResult<InsuranceReferralAccepted>> RequestGopAsync(GopRequestMessage request, IntegrationContext context, CancellationToken ct = default) => Record("gop-request", context);
    public Task<IntegrationResult<InsuranceReferralAccepted>> AssignCaseAsync(AssistanceAssignmentRequest request, IntegrationContext context, CancellationToken ct = default) => Record("assistance", context);
    public Task<IntegrationResult<InsuranceReferralAccepted>> RequestAdmissionAsync(HospitalAdmissionRequest request, IntegrationContext context, CancellationToken ct = default) => Record("admission", context);
    public Task<IntegrationResult<InsuranceReferralAccepted>> TransmitAsync(GopTransmission gop, IntegrationContext context, CancellationToken ct = default) => Record("gop-transmit", context);
    public Task<IntegrationResult<InsuranceReferralAccepted>> RequestAsync(EvacuationProviderRequest request, IntegrationContext context, CancellationToken ct = default) => Record("evacuation", context);

    public Task<IntegrationResult<EligibilityResponse>> CheckEligibilityAsync(EligibilityRequest request, IntegrationContext context, CancellationToken ct = default) =>
        Task.FromResult(IntegrationResult<EligibilityResponse>.Ok(new EligibilityResponse("Eligible", "fake", request.PolicyNumber)));

    // Simulator control: the fake "external system" posts real signed webhooks into the in-memory API.
    public Task<(bool Ok, string? Error)> PingAsync(CancellationToken ct = default) => Task.FromResult((true, (string?)null));
    public Task<IReadOnlyList<SimulatedProviderBehavior>> GetBehaviorsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<SimulatedProviderBehavior>>([]);
    public Task SetBehaviorAsync(SimulatedProviderBehavior behavior, CancellationToken ct = default) => Task.CompletedTask;
    public Task ApproveIdentityAsync(string transactionId, CancellationToken ct = default) => Task.CompletedTask;

    public async Task<IReadOnlyList<int>> EmitBorderEventAsync(BorderCrossingNotification notification, int deliveryCount, CancellationToken ct = default)
    {
        var statuses = new List<int>();
        for (var i = 0; i < deliveryCount; i++) statuses.Add(await PostAsync("/api/integrations/webhooks/border-control", notification));
        return statuses;
    }

    public Task<int> EmitWebhookAsync(string kind, string code, SimulatedWebhookEvent e, CancellationToken ct = default) =>
        PostAsync(kind switch { "insurer" => $"/api/integrations/webhooks/insurers/{code}", "hospital" => $"/api/integrations/webhooks/hospitals/{code}", _ => $"/api/integrations/webhooks/evacuation/{code}" }, e);

    private async Task<int> PostAsync(string path, object payload)
    {
        var body = JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        using var client = ClientFactory!();
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        request.Headers.TryAddWithoutValidation(WebhookSignature.HeaderName, WebhookSignature.Create(MaakomApiFactory.WebhookKey, body, DateTimeOffset.UtcNow));
        return (int)(await client.SendAsync(request)).StatusCode;
    }
}

public class FakeChannel : ISmsProvider, IWhatsAppProvider, IEmailProvider, IPushNotificationProvider
{
    private readonly FakeExternalSystems _owner;
    public FakeChannel(string channel, FakeExternalSystems owner) { Channel = channel; _owner = owner; }
    public string Channel { get; }
    public ConcurrentQueue<OutboundMessage> Sent { get; } = new();

    public Task<IntegrationResult<MessageAccepted>> SendAsync(OutboundMessage message, IntegrationContext context, CancellationToken ct = default)
    {
        Sent.Enqueue(message);
        _owner.Calls.Enqueue(("message:" + Channel, context.IdempotencyKey));
        return Task.FromResult(IntegrationResult<MessageAccepted>.Ok(new MessageAccepted("MSG-" + context.IdempotencyKey[..8])));
    }
}

public static class HttpExtensions
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task<JsonElement> JsonAsync(this HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"{(int)response.StatusCode} {response.RequestMessage?.RequestUri}: {text}", null, response.StatusCode);
        return string.IsNullOrWhiteSpace(text) ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    public static async Task<JsonElement> GetJsonAsync(this HttpClient c, string url) => await (await c.GetAsync(url)).JsonAsync();
    public static async Task<JsonElement> PostJsonAsync(this HttpClient c, string url, object? body = null) => await (await c.PostAsJsonAsync(url, body ?? new { }, Json)).JsonAsync();
    public static string Str(this JsonElement e, string name) => e.GetProperty(name).ValueKind == JsonValueKind.Null ? "" : e.GetProperty(name).ToString();
}
