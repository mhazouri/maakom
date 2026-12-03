using Volo.Abp.Domain.Entities;

namespace Maakom.Audit;

/// <summary>
/// Business audit trail (who did what to which record, and why). Complements the ABP HTTP/entity audit log (AbpAuditLogs).
/// Details are redacted: national identifiers, coordinates and medical content are never written here.
/// </summary>
public class AuditTrailEntry : Entity<Guid>
{
    public DateTime OccurredAt { get; set; }
    public Guid? ActorUserId { get; set; }
    public string? ActorName { get; set; }
    public string? ActorRoles { get; set; }
    public Guid? ActorOrganizationId { get; set; }
    public string Action { get; set; } = default!;
    public string EntityType { get; set; } = default!;
    public string? EntityId { get; set; }
    public Guid? CaseId { get; set; }
    public string? Details { get; set; }
    public string? Reason { get; set; }
    public string? ClientIp { get; set; }
    public string? CorrelationId { get; set; }
    public bool Succeeded { get; set; } = true;

    protected AuditTrailEntry() { }

    public AuditTrailEntry(Guid id, DateTime at, string action, string entityType, string? entityId) : base(id)
    {
        OccurredAt = at;
        Action = action;
        EntityType = entityType;
        EntityId = entityId;
    }
}
