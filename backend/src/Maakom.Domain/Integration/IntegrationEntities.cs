using Volo.Abp.Domain.Entities;

namespace Maakom.Integration;

/// <summary>
/// Transactional outbox: written in the same database transaction as the business change, dispatched by a background worker
/// with retries. Guarantees that integration side effects are never lost and never sent for rolled-back changes.
/// </summary>
public class OutboxMessage : Entity<Guid>
{
    public string EventType { get; set; } = default!;
    public string Payload { get; set; } = default!;
    public DateTime OccurredAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
    public DateTime NextAttemptAt { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
    public bool DeadLettered { get; set; }
    public string? CorrelationId { get; set; }
    public Guid? CaseId { get; set; }

    protected OutboxMessage() { }

    public OutboxMessage(Guid id, string eventType, string payload, DateTime at, string? correlationId, Guid? caseId) : base(id)
    {
        EventType = eventType;
        Payload = payload;
        OccurredAt = at;
        NextAttemptAt = at;
        CorrelationId = correlationId;
        CaseId = caseId;
    }
}

/// <summary>
/// Inbox / deduplication store. A unique (Source, MessageId) pair guarantees each inbound webhook, border event or
/// outbox handler invocation takes effect exactly once.
/// </summary>
public class InboxMessage : Entity<Guid>
{
    public string Source { get; set; } = default!;
    public string MessageId { get; set; } = default!;
    public string EventType { get; set; } = default!;
    public DateTime ReceivedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
    public string? CorrelationId { get; set; }

    protected InboxMessage() { }

    public InboxMessage(Guid id, string source, string messageId, string eventType, DateTime at) : base(id)
    {
        Source = source;
        MessageId = messageId;
        EventType = eventType;
        ReceivedAt = at;
    }
}

/// <summary>Observable log of every interaction with an external (simulated) system: direction, outcome, attempts, references.</summary>
public class IntegrationEvent : Entity<Guid>
{
    public string Provider { get; set; } = default!;
    public IntegrationDirection Direction { get; set; }
    public string Operation { get; set; } = default!;
    public IntegrationEventStatus Status { get; set; }
    public string? IdempotencyKey { get; set; }
    public string? ExternalReference { get; set; }
    public Guid? CaseId { get; set; }
    public string? CaseReference { get; set; }
    public int Attempts { get; set; }
    public int? HttpStatus { get; set; }
    public long? ElapsedMilliseconds { get; set; }
    /// <summary>Redacted summary of the payload (no national identifiers, coordinates or medical text).</summary>
    public string? PayloadSummary { get; set; }
    public string? Error { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? CorrelationId { get; set; }

    protected IntegrationEvent() { }

    public IntegrationEvent(Guid id, string provider, IntegrationDirection direction, string operation, DateTime at) : base(id)
    {
        Provider = provider;
        Direction = direction;
        Operation = operation;
        CreatedAt = at;
        Status = IntegrationEventStatus.Pending;
    }
}
