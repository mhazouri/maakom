namespace Maakom.Integrations;

/// <summary>Webhook payload emitted by a simulated external system (same JSON shape the platform webhooks accept).</summary>
public sealed record SimulatedWebhookEvent(
    string EventId,
    string Type,
    Guid? CaseId = null,
    string? CaseReference = null,
    string? ExternalReference = null,
    string? Reason = null,
    decimal? Amount = null,
    string? Currency = null,
    string? GopReference = null,
    int? ValidityDays = null,
    string? Ward = null,
    string? Milestone = null,
    string? MessageId = null,
    string? Status = null);

/// <summary>Configurable behaviour of one simulated provider (Success / Reject / Delay / TemporaryFailure / PermanentFailure / Manual).</summary>
public sealed record SimulatedProviderBehavior(string Provider, string Code, string Behavior, int DelaySeconds, string AutoRespond);

/// <summary>
/// Control plane of the local integration simulator (mock-services container). Used only by the demonstration
/// Integration Simulator UI: it asks the simulated external systems to emit signed events back to the platform.
/// </summary>
public interface IExternalSystemSimulator
{
    Task<(bool Ok, string? Error)> PingAsync(CancellationToken ct = default);
    Task<IReadOnlyList<SimulatedProviderBehavior>> GetBehaviorsAsync(CancellationToken ct = default);
    Task SetBehaviorAsync(SimulatedProviderBehavior behavior, CancellationToken ct = default);
    /// <summary>Simulated border control publishes a crossing event (optionally delivered several times to test deduplication).</summary>
    Task<IReadOnlyList<int>> EmitBorderEventAsync(BorderCrossingNotification notification, int deliveryCount, CancellationToken ct = default);
    /// <summary>Simulated insurer / hospital / evacuation provider sends a signed webhook. kind = insurer | hospital | evacuation</summary>
    Task<int> EmitWebhookAsync(string kind, string code, SimulatedWebhookEvent e, CancellationToken ct = default);
    /// <summary>Simulates the citizen approving a national-identity (Nafath-style) request on their phone.</summary>
    Task ApproveIdentityAsync(string transactionId, CancellationToken ct = default);
}
