using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Entities.Auditing;

namespace Maakom.Cases;

/// <summary>History of officer assignments (assignment, reassignment, supervisor escalation).</summary>
public class CaseAssignment : CreationAuditedEntity<Guid>
{
    public Guid CaseId { get; set; }
    public Guid AssigneeUserId { get; set; }
    public string AssigneeName { get; set; } = default!;
    public Guid? AssignedByUserId { get; set; }
    public string? AssignedByName { get; set; }
    public DateTime AssignedAt { get; set; }
    public DateTime? EndedAt { get; set; }
    public string? Reason { get; set; }
    public bool IsCurrent { get; set; }

    protected CaseAssignment() { }

    public CaseAssignment(Guid id, Guid caseId, Guid assigneeUserId, string assigneeName, DateTime at) : base(id)
    {
        CaseId = caseId;
        AssigneeUserId = assigneeUserId;
        AssigneeName = assigneeName;
        AssignedAt = at;
        IsCurrent = true;
    }
}

/// <summary>Every location report for a case (initial SOS, manual correction, consented in-case updates).</summary>
public class CaseLocation : Entity<Guid>
{
    public Guid CaseId { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public double? AccuracyMeters { get; set; }
    public string? Text { get; set; }
    public CaseLocationSource Source { get; set; }
    public DateTime CapturedAt { get; set; }
    public Guid? ReportedByUserId { get; set; }

    protected CaseLocation() { }

    public CaseLocation(Guid id, Guid caseId, double? lat, double? lng, double? accuracy, string? text, CaseLocationSource source, DateTime at) : base(id)
    {
        CaseId = caseId;
        Latitude = lat;
        Longitude = lng;
        AccuracyMeters = accuracy;
        Text = text;
        Source = source;
        CapturedAt = at;
    }
}

/// <summary>Persistent case timeline entry. Visibility controls who can see it; internal entries never reach the citizen.</summary>
public class CaseTimelineEvent : Entity<Guid>
{
    public Guid CaseId { get; set; }
    public string EventType { get; set; } = default!;
    public CaseVisibility Visibility { get; set; }
    public string TitleEn { get; set; } = default!;
    public string TitleAr { get; set; } = default!;
    public string? DescriptionEn { get; set; }
    public string? DescriptionAr { get; set; }
    public DateTime OccurredAt { get; set; }
    public Guid? ActorUserId { get; set; }
    public string? ActorName { get; set; }
    public Guid? ActorOrganizationId { get; set; }
    public string? CorrelationId { get; set; }

    protected CaseTimelineEvent() { }

    public CaseTimelineEvent(Guid id, Guid caseId, string eventType, CaseVisibility visibility, string titleEn, string titleAr, DateTime occurredAt) : base(id)
    {
        CaseId = caseId;
        EventType = eventType;
        Visibility = visibility;
        TitleEn = titleEn;
        TitleAr = titleAr;
        OccurredAt = occurredAt;
    }
}

/// <summary>Immutable record of every state-machine transition: actor, timestamp, reason and correlation ID.</summary>
public class StateTransition : Entity<Guid>
{
    public Guid CaseId { get; set; }
    public CaseStateMachine Machine { get; set; }
    public string FromState { get; set; } = default!;
    public string ToState { get; set; } = default!;
    public string? Reason { get; set; }
    public Guid? ActorUserId { get; set; }
    public string? ActorName { get; set; }
    public Guid? ActorOrganizationId { get; set; }
    public DateTime OccurredAt { get; set; }
    public string? CorrelationId { get; set; }

    protected StateTransition() { }

    public StateTransition(Guid id, Guid caseId, StateChange change, string? reason, DateTime at) : base(id)
    {
        CaseId = caseId;
        Machine = change.Machine;
        FromState = change.From;
        ToState = change.To;
        Reason = reason;
        OccurredAt = at;
    }
}

public class CaseNote : FullAuditedEntity<Guid>
{
    public Guid CaseId { get; set; }
    public string Text { get; set; } = default!;
    public CaseVisibility Visibility { get; set; }
    public string? AuthorName { get; set; }
    public Guid? AuthorOrganizationId { get; set; }

    protected CaseNote() { }

    public CaseNote(Guid id, Guid caseId, string text, CaseVisibility visibility) : base(id)
    {
        CaseId = caseId;
        Text = text;
        Visibility = visibility;
    }
}

/// <summary>Consular assistance actions recorded by embassy officers (visits, documents, family liaison...).</summary>
public class ConsularAssistanceRecord : CreationAuditedEntity<Guid>
{
    public Guid CaseId { get; set; }
    public Guid EmbassyOrganizationId { get; set; }
    public string AssistanceType { get; set; } = default!;
    public string Details { get; set; } = default!;
    public DateTime PerformedAt { get; set; }
    public string? OfficerName { get; set; }

    protected ConsularAssistanceRecord() { }

    public ConsularAssistanceRecord(Guid id, Guid caseId, Guid embassyOrganizationId, string type, string details, DateTime at) : base(id)
    {
        CaseId = caseId;
        EmbassyOrganizationId = embassyOrganizationId;
        AssistanceType = type;
        Details = details;
        PerformedAt = at;
    }
}
