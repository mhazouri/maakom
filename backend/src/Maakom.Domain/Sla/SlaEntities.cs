using Maakom.Cases;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Entities.Auditing;

namespace Maakom.Sla;

/// <summary>
/// Configurable SLA target. Seeded values are demonstration configuration, not contractual or approved regulatory commitments.
/// </summary>
public class SlaPolicy : FullAuditedAggregateRoot<Guid>
{
    public string Code { get; set; } = default!;
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public SlaAction Action { get; set; }
    /// <summary>When set, the policy applies only to cases of this priority.</summary>
    public CasePriority? AppliesToPriority { get; set; }
    /// <summary>When set, the policy applies to every priority except this one.</summary>
    public CasePriority? ExcludesPriority { get; set; }
    public int TargetSeconds { get; set; }
    /// <summary>Percentage of the target after which the SLA enters the warning state.</summary>
    public int WarningPercent { get; set; } = 75;
    public bool IsRecurring { get; set; }
    public bool NotifySupervisor { get; set; } = true;
    public bool NotifyInsurer { get; set; }
    public bool IsActive { get; set; } = true;

    protected SlaPolicy() { }

    public SlaPolicy(Guid id, string code, string nameEn, string nameAr, SlaAction action, int targetSeconds) : base(id)
    {
        Code = code;
        NameEn = nameEn;
        NameAr = nameAr;
        Action = action;
        TargetSeconds = targetSeconds;
    }

    public bool AppliesTo(CasePriority priority) =>
        (AppliesToPriority is null || AppliesToPriority == priority) && (ExcludesPriority is null || ExcludesPriority != priority);
}

/// <summary>A running SLA clock for one case. Persistent, so breach detection is restart-safe.</summary>
public class SlaInstance : Entity<Guid>
{
    public Guid CaseId { get; set; }
    public Guid PolicyId { get; set; }
    public string PolicyCode { get; set; } = default!;
    public SlaAction Action { get; set; }
    public int Iteration { get; set; } = 1;
    public DateTime StartedAt { get; set; }
    public DateTime WarningAt { get; set; }
    public DateTime DueAt { get; set; }
    public SlaInstanceStatus Status { get; set; }
    public DateTime? MetAt { get; set; }
    public DateTime? BreachedAt { get; set; }
    public double? ElapsedSeconds { get; set; }
    /// <summary>Acceleration factor applied when the clock started (demonstration mode).</summary>
    public int AccelerationFactor { get; set; } = 1;

    protected SlaInstance() { }

    public SlaInstance(Guid id, Guid caseId, SlaPolicy policy, DateTime startedAt, int accelerationFactor, int iteration = 1) : base(id)
    {
        CaseId = caseId;
        PolicyId = policy.Id;
        PolicyCode = policy.Code;
        Action = policy.Action;
        Iteration = iteration;
        StartedAt = startedAt;
        AccelerationFactor = Math.Max(1, accelerationFactor);
        var target = TimeSpan.FromSeconds((double)policy.TargetSeconds / AccelerationFactor);
        DueAt = startedAt + target;
        WarningAt = startedAt + TimeSpan.FromSeconds(target.TotalSeconds * policy.WarningPercent / 100.0);
        Status = SlaInstanceStatus.Running;
    }

    public bool IsOpen => Status is SlaInstanceStatus.Running or SlaInstanceStatus.Warning;

    public void Meet(DateTime at)
    {
        if (!IsOpen && Status != SlaInstanceStatus.Breached) return;
        MetAt = at;
        ElapsedSeconds = (at - StartedAt).TotalSeconds;
        // A breached SLA stays breached for reporting; it is only closed.
        if (Status != SlaInstanceStatus.Breached) Status = SlaInstanceStatus.Met;
    }

    public void Cancel() { if (IsOpen) Status = SlaInstanceStatus.Cancelled; }
}

public class Escalation : FullAuditedAggregateRoot<Guid>
{
    public Guid CaseId { get; set; }
    public Guid? SlaInstanceId { get; set; }
    public EscalationType Type { get; set; }
    public EscalationStatus Status { get; set; }
    public int Level { get; set; } = 1;
    public string Reason { get; set; } = default!;
    public string? TargetRole { get; set; }
    public Guid? TargetOrganizationId { get; set; }
    public DateTime RaisedAt { get; set; }
    public Guid? RaisedByUserId { get; set; }
    public DateTime? AcknowledgedAt { get; set; }
    public Guid? AcknowledgedByUserId { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public string? ResolutionNotes { get; set; }

    protected Escalation() { }

    public Escalation(Guid id, Guid caseId, EscalationType type, string reason, DateTime at) : base(id)
    {
        CaseId = caseId;
        Type = type;
        Reason = reason;
        RaisedAt = at;
        Status = EscalationStatus.Open;
    }
}
