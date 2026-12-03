using Maakom.Cases;
using Maakom.Communication;

namespace Maakom.Events;

// Local events published on unit-of-work completion (i.e. only after the change is committed).
// The host translates them into SignalR messages; the Redis backplane fans them out across instances.

public sealed class CaseChangedEvent
{
    public Guid CaseId { get; init; }
    public string ReferenceNumber { get; init; } = default!;
    public string ChangeType { get; init; } = default!;
    public bool IsNewCase { get; init; }
    public Guid? CitizenId { get; init; }
    public Guid? InsuranceCompanyId { get; init; }
    public Guid? AssistanceOrganizationId { get; init; }
    public Guid? EmbassyOrganizationId { get; init; }
    public Guid? ReportedByOrganizationId { get; init; }
    public string CountryCode { get; init; } = default!;
    public EmergencyCaseStatus Status { get; init; }
    public CasePriority Priority { get; init; }
    public CaseVisibility Visibility { get; init; }
    public DateTime OccurredAt { get; init; }
}

public sealed class CaseMessagePostedEvent
{
    public Guid CaseId { get; init; }
    public Guid ConversationId { get; init; }
    public ConversationType ConversationType { get; init; }
    public Guid MessageId { get; init; }
    public Guid? CitizenId { get; init; }
    public Guid? InsuranceCompanyId { get; init; }
    public Guid? AssistanceOrganizationId { get; init; }
    public Guid? EmbassyOrganizationId { get; init; }
    public string CountryCode { get; init; } = default!;
    public string SenderName { get; init; } = default!;
}

public sealed class MessageStatusChangedEvent
{
    public Guid CaseId { get; init; }
    public Guid ConversationId { get; init; }
    public IReadOnlyList<Guid> MessageIds { get; init; } = Array.Empty<Guid>();
    public string Status { get; init; } = default!;
}

public sealed class NotificationCreatedEvent
{
    public Guid UserId { get; init; }
    public Guid NotificationId { get; init; }
    public string TitleEn { get; init; } = default!;
    public string TitleAr { get; init; } = default!;
    public string BodyEn { get; init; } = default!;
    public string BodyAr { get; init; } = default!;
    public string Severity { get; init; } = "info";
    public Guid? CaseId { get; init; }
    public string? Link { get; init; }
}

public sealed class CrashEventRaisedEvent
{
    public Guid CitizenId { get; init; }
    public Guid CrashEventId { get; init; }
    public DateTime ConfirmationDeadline { get; init; }
}

public sealed class CoverageChangedEvent
{
    public Guid CitizenId { get; init; }
    public Guid CoverageId { get; init; }
    public string Status { get; init; } = default!;
}

public sealed class SlaStatusChangedEvent
{
    public Guid CaseId { get; init; }
    public string ReferenceNumber { get; init; } = default!;
    public string PolicyCode { get; init; } = default!;
    public string Status { get; init; } = default!;
}
