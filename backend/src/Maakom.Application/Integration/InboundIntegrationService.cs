using Maakom.Cases;
using Maakom.Common;
using Maakom.Evacuation;
using Maakom.Gop;
using Maakom.Hospitals;
using Maakom.Insurance;
using Maakom.Integrations;
using Maakom.Notifications;
using Maakom.Security;
using Microsoft.Extensions.Logging;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Timing;

namespace Maakom.Integration;

/// <summary>Signed webhook payload from a (simulated) insurer, hospital, evacuation provider or messaging gateway.</summary>
public class WebhookEventDto
{
    public string EventId { get; set; } = default!;
    public string Type { get; set; } = default!;
    public Guid? CaseId { get; set; }
    public string? CaseReference { get; set; }
    public string? ExternalReference { get; set; }
    public string? Reason { get; set; }
    public decimal? Amount { get; set; }
    public string? Currency { get; set; }
    public string? GopReference { get; set; }
    public int? ValidityDays { get; set; }
    public string? Ward { get; set; }
    public string? Milestone { get; set; }
    public string? MessageId { get; set; }
    public string? Status { get; set; }
}

public sealed record InboundResult(bool Duplicate, string Outcome);

/// <summary>
/// Processes verified inbound integration events exactly once: the (source, event id) pair is recorded in the inbox in the
/// same transaction as the business change, so redelivered or replayed events have no further effect.
/// </summary>
public class InboundIntegrationService : ITransientDependency
{
    private readonly IRepository<InboxMessage, Guid> _inbox;
    private readonly IRepository<IntegrationEvent, Guid> _log;
    private readonly IRepository<EmergencyCase, Guid> _cases;
    private readonly IRepository<InsuranceCompany, Guid> _insurers;
    private readonly IRepository<Hospital, Guid> _hospitals;
    private readonly IRepository<GuaranteeOfPayment, Guid> _gops;
    private readonly IRepository<MedicalEvacuation, Guid> _evacuations;
    private readonly IRepository<NotificationDelivery, Guid> _deliveries;
    private readonly CoverageManager _coverage;
    private readonly PartnerCaseAppService _partner;
    private readonly EvacuationAppService _evacuation;
    private readonly CaseWorkflowManager _workflow;
    private readonly IGuidGenerator _guid;
    private readonly IClock _clock;
    private readonly IRequestContext _request;
    private readonly ILogger<InboundIntegrationService> _logger;

    public InboundIntegrationService(
        IRepository<InboxMessage, Guid> inbox,
        IRepository<IntegrationEvent, Guid> log,
        IRepository<EmergencyCase, Guid> cases,
        IRepository<InsuranceCompany, Guid> insurers,
        IRepository<Hospital, Guid> hospitals,
        IRepository<GuaranteeOfPayment, Guid> gops,
        IRepository<MedicalEvacuation, Guid> evacuations,
        IRepository<NotificationDelivery, Guid> deliveries,
        CoverageManager coverage,
        PartnerCaseAppService partner,
        EvacuationAppService evacuation,
        CaseWorkflowManager workflow,
        IGuidGenerator guid,
        IClock clock,
        IRequestContext request,
        ILogger<InboundIntegrationService> logger)
    {
        _inbox = inbox;
        _log = log;
        _cases = cases;
        _insurers = insurers;
        _hospitals = hospitals;
        _gops = gops;
        _evacuations = evacuations;
        _deliveries = deliveries;
        _coverage = coverage;
        _partner = partner;
        _evacuation = evacuation;
        _workflow = workflow;
        _guid = guid;
        _clock = clock;
        _request = request;
        _logger = logger;
    }

    private async Task<bool> TryRegisterAsync(string source, string messageId, string eventType)
    {
        if (await _inbox.AnyAsync(i => i.Source == source && i.MessageId == messageId)) return false;
        await _inbox.InsertAsync(new InboxMessage(_guid.Create(), source, messageId, eventType, _clock.Now) { ProcessedAt = _clock.Now, CorrelationId = _request.CorrelationId }, autoSave: true);
        return true;
    }

    private async Task LogAsync(string provider, string operation, IntegrationEventStatus status, string? externalRef, Guid? caseId, string? caseRef, string? summary, string? error = null)
    {
        await _log.InsertAsync(new IntegrationEvent(_guid.Create(), provider, IntegrationDirection.Inbound, operation, _clock.Now)
        {
            Status = status,
            ExternalReference = externalRef,
            CaseId = caseId,
            CaseReference = caseRef,
            Attempts = 1,
            PayloadSummary = summary,
            Error = error,
            CompletedAt = _clock.Now,
            CorrelationId = _request.CorrelationId
        });
    }

    public async Task<InboundResult> ProcessBorderEventAsync(BorderCrossingNotification n)
    {
        if (!await TryRegisterAsync(InboxSources.BorderControl, n.EventId, n.Direction))
        {
            await LogAsync("border-control", $"border.{n.Direction.ToLowerInvariant()}", IntegrationEventStatus.Duplicate, n.EventId, null, null,
                $"event={n.EventId}; country={n.CountryCode}", "Duplicate delivery ignored (inbox)");
            return new InboundResult(true, "duplicate");
        }
        var outcome = await _coverage.ProcessBorderEventAsync(n, _request.CorrelationId);
        await LogAsync("border-control", $"border.{n.Direction.ToLowerInvariant()}",
            outcome.IsDuplicate ? IntegrationEventStatus.Duplicate : IntegrationEventStatus.Succeeded, n.EventId, null, null,
            $"event={n.EventId}; direction={n.Direction}; country={n.CountryCode}; status={outcome.Event.Status}; notes={outcome.Event.ProcessingNotes}");
        return new InboundResult(outcome.IsDuplicate, outcome.Event.Status.ToString());
    }

    public async Task<InboundResult> ProcessInsurerEventAsync(string insurerCode, WebhookEventDto e)
    {
        if (!await TryRegisterAsync($"{InboxSources.Insurer}:{insurerCode}", e.EventId, e.Type))
        {
            await LogAsync($"insurer:{insurerCode}", e.Type, IntegrationEventStatus.Duplicate, e.ExternalReference, e.CaseId, e.CaseReference, $"event={e.EventId}", "Duplicate delivery ignored (inbox)");
            return new InboundResult(true, "duplicate");
        }
        var insurer = await _insurers.FirstOrDefaultAsync(i => i.Code == insurerCode) ?? throw new BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", "Unknown insurer.");
        var c = await FindCaseAsync(e);
        // An insurer system can only act on cases referred to that insurer.
        if (c.InsuranceCompanyId != insurer.Id) throw new BusinessException(MaakomErrorCodes.NotAuthorizedForCase);
        var actor = SystemActor($"{insurer.NameEn} (integration)", insurer.OrganizationId);

        switch (e.Type)
        {
            case "referral.acknowledged":
                await _partner.ApplyInsurerResponseAsync(c, actor, InsuranceReferralStatus.Acknowledged, e.ExternalReference, e.Reason);
                break;
            case "referral.accepted":
                await _partner.ApplyInsurerResponseAsync(c, actor, InsuranceReferralStatus.Accepted, e.ExternalReference, e.Reason);
                break;
            case "referral.rejected":
                await _partner.ApplyInsurerResponseAsync(c, actor, InsuranceReferralStatus.Rejected, e.ExternalReference, e.Reason ?? "Rejected by insurer system");
                break;
            case "gop.issued":
            case "gop.rejected":
                var gop = await FindGopAsync(c, e.GopReference);
                if (e.Type == "gop.issued")
                    await _partner.ApplyGopIssueAsync(gop, c, actor, e.Amount, e.Currency, e.ValidityDays ?? 30, null, e.ExternalReference);
                else
                    await _partner.ApplyGopRejectAsync(gop, c, actor, e.Reason ?? "Rejected by insurer system");
                break;
            default:
                throw new BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", $"Unsupported insurer event type '{e.Type}'.");
        }
        await LogAsync($"insurer:{insurerCode}", e.Type, IntegrationEventStatus.Succeeded, e.ExternalReference, c.Id, c.ReferenceNumber, $"event={e.EventId}; gop={e.GopReference}");
        return new InboundResult(false, "processed");
    }

    public async Task<InboundResult> ProcessHospitalEventAsync(string hospitalCode, WebhookEventDto e)
    {
        if (!await TryRegisterAsync($"{InboxSources.Hospital}:{hospitalCode}", e.EventId, e.Type)) return new InboundResult(true, "duplicate");
        var hospital = await _hospitals.FirstOrDefaultAsync(h => h.Code == hospitalCode) ?? throw new BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", "Unknown hospital.");
        var c = await FindCaseAsync(e);
        if (c.HospitalId != hospital.Id) throw new BusinessException(MaakomErrorCodes.NotAuthorizedForCase);
        var actor = SystemActor($"{hospital.NameEn} (hospital system)", null);
        switch (e.Type)
        {
            case "admission.accepted":
                await _partner.ApplyHospitalResponseAsync(c, actor, true, e.Ward, null, e.ExternalReference, e.Reason);
                break;
            case "admission.declined":
                await _partner.ApplyHospitalResponseAsync(c, actor, false, null, null, e.ExternalReference, e.Reason ?? "No capacity");
                break;
            case "patient.admitted":
                if (c.TreatmentStatus == TreatmentStatus.HospitalIdentified) await _partner.ApplyHospitalResponseAsync(c, actor, true, e.Ward, null, e.ExternalReference, null);
                await _partner.ApplyTreatmentStatusAsync(c, actor, TreatmentStatus.Admitted, e.Reason);
                break;
            case "treatment.started":
                await _partner.ApplyTreatmentStatusAsync(c, actor, TreatmentStatus.UnderTreatment, e.Reason);
                break;
            case "patient.discharged":
                await _partner.ApplyTreatmentStatusAsync(c, actor, TreatmentStatus.Discharged, e.Reason);
                break;
            default:
                throw new BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", $"Unsupported hospital event type '{e.Type}'.");
        }
        await LogAsync($"hospital:{hospitalCode}", e.Type, IntegrationEventStatus.Succeeded, e.ExternalReference, c.Id, c.ReferenceNumber, $"event={e.EventId}");
        return new InboundResult(false, "processed");
    }

    public async Task<InboundResult> ProcessEvacuationEventAsync(string providerCode, WebhookEventDto e)
    {
        if (!await TryRegisterAsync($"{InboxSources.Evacuation}:{providerCode}", e.EventId, e.Type)) return new InboundResult(true, "duplicate");
        var c = await FindCaseAsync(e);
        var evac = (await _evacuations.GetListAsync(x => x.CaseId == c.Id, includeDetails: true)).OrderByDescending(x => x.RequestedAt).FirstOrDefault()
                   ?? throw new BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", "No evacuation for this case.");
        if (!Enum.TryParse<EvacuationMilestone>(e.Milestone, true, out var milestone))
            throw new BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", "Unknown milestone.");
        var actor = SystemActor($"Evacuation provider {providerCode} (integration)", null);
        await _evacuation.ApplyProgressAsync(evac, c, actor, milestone, e.Reason);
        await _evacuations.UpdateAsync(evac, autoSave: true);
        await _workflow.SaveAsync(c, "Evacuation" + milestone);
        await LogAsync($"evacuation:{providerCode}", e.Type, IntegrationEventStatus.Succeeded, e.ExternalReference, c.Id, c.ReferenceNumber, $"event={e.EventId}; milestone={milestone}");
        return new InboundResult(false, "processed");
    }

    public async Task<InboundResult> ProcessGatewayReceiptAsync(string channel, WebhookEventDto e)
    {
        if (!await TryRegisterAsync($"{InboxSources.Gateway}:{channel}", e.EventId, e.Type)) return new InboundResult(true, "duplicate");
        var d = await _deliveries.FirstOrDefaultAsync(x => x.ExternalMessageId == e.MessageId);
        if (d is null) return new InboundResult(false, "unknown-message");
        if (string.Equals(e.Status, "delivered", StringComparison.OrdinalIgnoreCase))
        {
            d.Status = DeliveryStatus.Delivered;
            d.DeliveredAt = _clock.Now;
        }
        else if (string.Equals(e.Status, "failed", StringComparison.OrdinalIgnoreCase))
        {
            d.Status = DeliveryStatus.Failed;
            d.LastError = e.Reason;
        }
        await _deliveries.UpdateAsync(d);
        return new InboundResult(false, "processed");
    }

    private async Task<EmergencyCase> FindCaseAsync(WebhookEventDto e)
    {
        EmergencyCase? c = null;
        if (e.CaseId.HasValue) c = await _cases.FindAsync(e.CaseId.Value);
        if (c is null && !string.IsNullOrWhiteSpace(e.CaseReference)) c = await _cases.FirstOrDefaultAsync(x => x.ReferenceNumber == e.CaseReference);
        return c ?? throw new BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", "Unknown case.");
    }

    private async Task<GuaranteeOfPayment> FindGopAsync(EmergencyCase c, string? reference)
    {
        var gops = await _gops.GetListAsync(g => g.CaseId == c.Id);
        var gop = (reference is null ? gops.OrderByDescending(g => g.RequestedAt) : gops.Where(g => g.Reference == reference)).FirstOrDefault();
        return gop ?? throw new BusinessException(MaakomErrorCodes.GopNotFoundForCase);
    }

    private static ActorScope SystemActor(string name, Guid? orgId) => new()
    {
        Name = name,
        IsSystem = true,
        OrganizationId = orgId,
        Roles = new HashSet<string>()
    };
}
