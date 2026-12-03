// MA'AKOM integration simulator – simulated external systems for the demonstration environment.
// Simulates: border control, insurers (eligibility, referrals, GOP), assistance providers, hospitals, evacuation providers,
// SMS / WhatsApp / e-mail / push gateways and a Nafath-style identity provider. It is NOT connected to any real system.
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using Maakom.Integrations;
using Maakom.MockServices;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpClient("platform", c =>
{
    c.BaseAddress = new Uri((builder.Configuration["Platform:BaseUrl"] ?? "http://api:8080").TrimEnd('/') + "/");
    c.Timeout = TimeSpan.FromSeconds(30);
});
builder.Services.AddSingleton<SimulatorState>();
builder.Services.AddSingleton<WebhookSender>();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase);
var app = builder.Build();

var apiKey = app.Configuration["MockServices:ApiKey"];
app.Use(async (ctx, next) =>
{
    // Shared-key authentication between the platform adapters and the simulator (internal network only).
    if (ctx.Request.Path.StartsWithSegments("/api") && !string.IsNullOrEmpty(apiKey) && ctx.Request.Headers["X-Api-Key"] != apiKey)
    {
        ctx.Response.StatusCode = 401;
        await ctx.Response.WriteAsJsonAsync(new { error = "invalid api key" });
        return;
    }
    await next();
});

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "maakom-mock-services", simulated = true }));

// ------------------------------------------------------------------ behaviours --------------------------------------
app.MapGet("/api/control/behaviors", (SimulatorState s) => s.Behaviors.Values.OrderBy(b => b.Provider).ThenBy(b => b.Code));
app.MapPut("/api/control/behaviors", (SimulatedProviderBehavior b, SimulatorState s) =>
{
    s.Behaviors[SimulatorState.Key(b.Provider, b.Code)] = b;
    return Results.Ok(b);
});
app.MapGet("/api/control/messages", (SimulatorState s) => s.Messages.Reverse().Take(200));
app.MapGet("/api/control/log", (SimulatorState s) => s.Log.Reverse().Take(200));

// ------------------------------------------------------------------ border control ----------------------------------
app.MapPost("/api/control/border/emit", async (BorderEmitRequest req, SimulatorState s, WebhookSender sender) =>
{
    s.BorderEvents.Add(req.Notification);
    var statuses = new List<int>();
    for (var i = 0; i < Math.Clamp(req.DeliveryCount, 1, 5); i++)
    {
        statuses.Add(await sender.SendAsync("api/integrations/webhooks/border-control", req.Notification, req.Notification.EventId));
    }
    s.AddLog($"border {req.Notification.Direction} {req.Notification.CountryCode} event {req.Notification.EventId} delivered {statuses.Count}x → {string.Join(",", statuses)}");
    return Results.Ok(new { statuses });
});
app.MapGet("/api/border/events", (DateTime? since, SimulatorState s) =>
    s.BorderEvents.Where(e => since is null || e.OccurredAtUtc >= since).OrderBy(e => e.OccurredAtUtc));

// ------------------------------------------------------------------ partner webhooks (simulator control) ------------
app.MapPost("/api/control/{kind}/{code}/emit", async (string kind, string code, SimulatedWebhookEvent e, SimulatorState s, WebhookSender sender) =>
{
    var path = kind switch
    {
        "insurer" => $"api/integrations/webhooks/insurers/{code}",
        "hospital" => $"api/integrations/webhooks/hospitals/{code}",
        "evacuation" => $"api/integrations/webhooks/evacuation/{code}",
        _ => null
    };
    if (path is null) return Results.BadRequest(new { error = "unknown kind" });
    var status = await sender.SendAsync(path, e, e.EventId);
    s.AddLog($"{kind}:{code} → {e.Type} (case {e.CaseReference}) → HTTP {status}");
    return Results.Ok(new { status });
});

// ------------------------------------------------------------------ insurers -----------------------------------------
app.MapPost("/api/insurers/{code}/eligibility", async (string code, EligibilityRequest req, SimulatorState s, HttpRequest http) =>
{
    if (s.Get("insurer", code).Behavior == "Reject")
        return Results.Ok(new { decision = "Ineligible", reason = "Policy not found in insurer system (simulated)" });
    var fail = await s.ApplyAsync("insurer", code);
    if (fail is not null) return fail;
    return Results.Ok(new { decision = "Eligible", reason = "Active policy (simulated)" });
});

app.MapPost("/api/insurers/{code}/coverages", async (string code, CoverageNotice req, SimulatorState s, HttpRequest http) =>
    await s.AcceptAsync("insurer", code, http, $"{code}-POL-", $"coverage {req.CertificateNumber}"));

app.MapPost("/api/insurers/{code}/referrals", async (string code, InsuranceReferralRequest req, SimulatorState s, HttpRequest http, WebhookSender sender) =>
{
    var result = await s.AcceptAsync("insurer", code, http, $"{code}-CLM-", $"referral {req.CaseReference}");
    var b = s.Get("insurer", code);
    if (s.LastAcceptedReference is { } externalRef && b.AutoRespond is "acknowledge" or "acknowledge-accept")
    {
        // Simulated insurer back-office responds asynchronously through its signed webhook.
        _ = Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(Math.Max(2, b.DelaySeconds)));
            await sender.SendAsync($"api/integrations/webhooks/insurers/{code}",
                new SimulatedWebhookEvent($"{code}-{Guid.NewGuid():N}", "referral.acknowledged", req.CaseId, req.CaseReference, externalRef), null);
            if (b.AutoRespond == "acknowledge-accept")
            {
                await Task.Delay(TimeSpan.FromSeconds(Math.Max(2, b.DelaySeconds)));
                await sender.SendAsync($"api/integrations/webhooks/insurers/{code}",
                    new SimulatedWebhookEvent($"{code}-{Guid.NewGuid():N}", "referral.accepted", req.CaseId, req.CaseReference, externalRef), null);
            }
        });
    }
    return result;
});

app.MapPost("/api/insurers/{code}/gop-requests", async (string code, GopRequestMessage req, SimulatorState s, HttpRequest http) =>
    await s.AcceptAsync("insurer", code, http, $"{code}-GOPREQ-", $"GOP request {req.GopReference}"));

// ------------------------------------------------------------------ assistance / hospitals / evacuation --------------
app.MapPost("/api/assistance/{code}/assignments", async (string code, AssistanceAssignmentRequest req, SimulatorState s, HttpRequest http) =>
    await s.AcceptAsync("assistance", code, http, $"{code}-ASG-", $"assignment {req.CaseReference}"));

app.MapPost("/api/hospitals/{code}/admission-requests", async (string code, HospitalAdmissionRequest req, SimulatorState s, HttpRequest http, WebhookSender sender) =>
{
    var result = await s.AcceptAsync("hospital", code, http, $"{code}-ADM-", $"admission {req.CaseReference}");
    var b = s.Get("hospital", code);
    if (s.LastAcceptedReference is { } externalRef && b.AutoRespond == "accept")
    {
        _ = Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(Math.Max(2, b.DelaySeconds)));
            await sender.SendAsync($"api/integrations/webhooks/hospitals/{code}",
                new SimulatedWebhookEvent($"{code}-{Guid.NewGuid():N}", "admission.accepted", req.CaseId, req.CaseReference, externalRef, Ward: "Emergency Department"), null);
        });
    }
    return result;
});

app.MapPost("/api/hospitals/{code}/guarantees", async (string code, GopTransmission req, SimulatorState s, HttpRequest http) =>
    await s.AcceptAsync("hospital", code, http, $"{code}-GOPRX-", $"GOP {req.GopReference} received"));

app.MapPost("/api/evacuation/{code}/requests", async (string code, EvacuationProviderRequest req, SimulatorState s, HttpRequest http) =>
    await s.AcceptAsync("evacuation", code, http, $"{code}-MSN-", $"evacuation {req.CaseReference}"));

// ------------------------------------------------------------------ messaging gateways -------------------------------
app.MapPost("/api/gateways/{channel}/messages", async (string channel, GatewayMessage msg, SimulatorState s, HttpRequest http, WebhookSender sender) =>
{
    var fail = await s.ApplyAsync("gateway", channel);
    if (fail is not null) return fail;
    var key = http.Headers[WebhookSignature.IdempotencyHeader].ToString();
    var id = s.Idempotent(key, () => $"{channel.ToUpperInvariant()}-{Guid.NewGuid():N}"[..20]);
    if (s.Messages.All(m => m.MessageId != id))
    {
        s.Messages.Enqueue(new StoredMessage(id, channel, msg.Recipient, msg.Subject, msg.Body, msg.Language, msg.Template, DateTime.UtcNow));
        while (s.Messages.Count > 500) s.Messages.TryDequeue(out _);
        _ = Task.Run(async () =>
        {
            await Task.Delay(1000);
            await sender.SendAsync($"api/integrations/webhooks/gateways/{channel}",
                new SimulatedWebhookEvent($"rcpt-{id}", "delivery", MessageId: id, Status: "delivered"), null);
        });
    }
    return Results.Accepted(value: new { messageId = id });
});

// ------------------------------------------------------------------ identity (Nafath-style, simulated) --------------
app.MapPost("/api/identity/nafath/transactions", (NafathStart req, SimulatorState s) =>
{
    if (string.IsNullOrWhiteSpace(req.NationalId) || req.NationalId.Length != 10) return Results.BadRequest(new { error = "invalid national id" });
    var tx = new IdentityTx(Guid.NewGuid().ToString("N"), req.NationalId, Random.Shared.Next(10, 99).ToString(), DateTime.UtcNow.AddMinutes(3), "Pending");
    s.Identity[tx.TransactionId] = tx;
    return Results.Ok(new { transactionId = tx.TransactionId, displayCode = tx.DisplayCode, expiresAtUtc = tx.ExpiresAtUtc });
});
app.MapGet("/api/identity/nafath/transactions/{id}", (string id, SimulatorState s) =>
{
    if (!s.Identity.TryGetValue(id, out var tx)) return Results.NotFound(new { error = "unknown transaction" });
    var state = tx.State == "Pending" && tx.ExpiresAtUtc < DateTime.UtcNow ? "Expired" : tx.State;
    return Results.Ok(new { transactionId = id, state, nationalId = tx.NationalId });
});
app.MapPost("/api/identity/nafath/transactions/{id}/approve", (string id, SimulatorState s) =>
{
    if (!s.Identity.TryGetValue(id, out var tx)) return Results.NotFound(new { error = "unknown transaction" });
    s.Identity[id] = tx with { State = "Approved" };
    return Results.Ok(new { transactionId = id, state = "Approved" });
});

app.Run();

namespace Maakom.MockServices
{
    public sealed record BorderEmitRequest(BorderCrossingNotification Notification, int DeliveryCount);
    public sealed record GatewayMessage(string Recipient, string? Subject, string Body, string? Language, string? Template);
    public sealed record StoredMessage(string MessageId, string Channel, string Recipient, string? Subject, string Body, string? Language, string? Template, DateTime ReceivedAtUtc);
    public sealed record NafathStart(string NationalId);
    public sealed record IdentityTx(string TransactionId, string NationalId, string DisplayCode, DateTime ExpiresAtUtc, string State);

    public class SimulatorState
    {
        public ConcurrentDictionary<string, SimulatedProviderBehavior> Behaviors { get; } = new();
        public ConcurrentDictionary<string, string> IdempotencyStore { get; } = new();
        public ConcurrentQueue<StoredMessage> Messages { get; } = new();
        public ConcurrentQueue<string> Log { get; } = new();
        public ConcurrentBag<BorderCrossingNotification> BorderEvents { get; } = new();
        public ConcurrentDictionary<string, IdentityTx> Identity { get; } = new();
        private static readonly AsyncLocal<string?> LastAccepted = new();
        public string? LastAcceptedReference => LastAccepted.Value;

        public SimulatorState()
        {
            foreach (var code in new[] { "GSI", "NCA", "RST" }) Set("insurer", code);
            foreach (var code in new[] { "GAP", "MAS", "EAN" }) Set("assistance", code);
            foreach (var code in new[] { "SKYCARE", "FALCON", "MEDFLIGHT", "DESERTWINGS", "CONTGROUND", "CAREESCORT" }) Set("evacuation", code);
            Set("hospital", "*");
            foreach (var ch in new[] { "sms", "whatsapp", "email", "push" }) Set("gateway", ch);

            void Set(string provider, string code) => Behaviors[Key(provider, code)] = new SimulatedProviderBehavior(provider, code, "Success", 0, "none");
        }

        public static string Key(string provider, string code) => $"{provider}:{code}".ToLowerInvariant();

        public SimulatedProviderBehavior Get(string provider, string code) =>
            Behaviors.TryGetValue(Key(provider, code), out var b) ? b
            : Behaviors.TryGetValue(Key(provider, "*"), out var any) ? any
            : new SimulatedProviderBehavior(provider, code, "Success", 0, "none");

        public void AddLog(string line)
        {
            Log.Enqueue($"{DateTime.UtcNow:HH:mm:ss} {line}");
            while (Log.Count > 500) Log.TryDequeue(out _);
        }

        /// <summary>Applies the configured behaviour. Returns an error result, or null to continue normally.</summary>
        public async Task<IResult?> ApplyAsync(string provider, string code)
        {
            var b = Get(provider, code);
            switch (b.Behavior)
            {
                case "TemporaryFailure":
                    AddLog($"{provider}:{code} simulated TEMPORARY failure (503)");
                    return Results.Json(new { error = "Service temporarily unavailable (simulated)" }, statusCode: 503);
                case "PermanentFailure":
                    AddLog($"{provider}:{code} simulated PERMANENT failure (400)");
                    return Results.Json(new { error = "Request rejected as invalid (simulated permanent failure)" }, statusCode: 400);
                case "Reject":
                    AddLog($"{provider}:{code} simulated business REJECTION (409)");
                    return Results.Json(new { error = "Rejected by counterpart (simulated)" }, statusCode: 409);
                case "Delay":
                    AddLog($"{provider}:{code} simulated DELAY {b.DelaySeconds}s");
                    await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(b.DelaySeconds, 0, 120)));
                    return null;
                default:
                    return null;
            }
        }

        /// <summary>Idempotent acceptance: the same Idempotency-Key always yields the same external reference.</summary>
        public async Task<IResult> AcceptAsync(string provider, string code, HttpRequest http, string prefix, string what)
        {
            LastAccepted.Value = null;
            var fail = await ApplyAsync(provider, code);
            if (fail is not null) return fail;
            var key = http.Headers[WebhookSignature.IdempotencyHeader].ToString();
            var created = false;
            var reference = Idempotent(key, () => { created = true; return $"{prefix}{Random.Shared.Next(100000, 999999)}"; });
            LastAccepted.Value = created ? reference : null;
            AddLog($"{provider}:{code} accepted {what} → {reference}{(created ? "" : " (idempotent replay)")}");
            return Results.Accepted(value: new { externalReference = reference });
        }

        public string Idempotent(string key, Func<string> factory) =>
            string.IsNullOrEmpty(key) ? factory() : IdempotencyStore.GetOrAdd(key, _ => factory());
    }

    /// <summary>Sends HMAC-signed webhooks to the platform.</summary>
    public class WebhookSender
    {
        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
        private readonly IHttpClientFactory _factory;
        private readonly string _secret;
        private readonly ILogger<WebhookSender> _logger;

        public WebhookSender(IHttpClientFactory factory, IConfiguration configuration, ILogger<WebhookSender> logger)
        {
            _factory = factory;
            _secret = configuration["Platform:WebhookSecret"] ?? "";
            _logger = logger;
        }

        public async Task<int> SendAsync(string path, object payload, string? eventId)
        {
            var body = JsonSerializer.Serialize(payload, Json);
            using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            request.Headers.TryAddWithoutValidation(WebhookSignature.HeaderName, WebhookSignature.Create(_secret, body, DateTimeOffset.UtcNow));
            if (eventId is not null) request.Headers.TryAddWithoutValidation(WebhookSignature.EventIdHeader, eventId);
            try
            {
                using var response = await _factory.CreateClient("platform").SendAsync(request);
                if (!response.IsSuccessStatusCode)
                    _logger.LogWarning("Webhook {Path} returned {Status}: {Body}", path, (int)response.StatusCode, await response.Content.ReadAsStringAsync());
                return (int)response.StatusCode;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Webhook {Path} failed", path);
                return 0;
            }
        }
    }
}
