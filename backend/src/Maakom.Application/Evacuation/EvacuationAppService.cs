using Maakom.Cases;
using Maakom.Common;
using Maakom.Hospitals;
using Maakom.Integration;
using Maakom.Integrations;
using Maakom.Notifications;
using Maakom.Permissions;
using Maakom.Security;
using Maakom.Sla;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;

namespace Maakom.Evacuation;

/// <summary>
/// Medical evacuation module. The evacuation lifecycle is independent from the case lifecycle. Fit-to-fly is recorded only by
/// an authorised medical reviewer from a clinician's assessment; the platform never derives a clinical decision.
/// </summary>
[Authorize]
public class EvacuationAppService : MaakomAppService
{
    private readonly IRepository<MedicalEvacuation, Guid> _evacuations;
    private readonly IRepository<MedicalClearance, Guid> _clearances;
    private readonly IRepository<TransportProvider, Guid> _providers;
    private readonly IRepository<Hospital, Guid> _hospitals;
    private readonly CaseViewBuilder _views;
    private readonly SlaManager _sla;
    private readonly NotificationManager _notifications;
    private readonly OutboxWriter _outbox;

    public EvacuationAppService(
        IRepository<MedicalEvacuation, Guid> evacuations,
        IRepository<MedicalClearance, Guid> clearances,
        IRepository<TransportProvider, Guid> providers,
        IRepository<Hospital, Guid> hospitals,
        CaseViewBuilder views,
        SlaManager sla,
        NotificationManager notifications,
        OutboxWriter outbox)
    {
        _evacuations = evacuations;
        _clearances = clearances;
        _providers = providers;
        _hospitals = hospitals;
        _views = views;
        _sla = sla;
        _notifications = notifications;
        _outbox = outbox;
    }

    private static void EnsureCoordinator(ActorScope actor)
    {
        if (!(actor.IsNationalOperations || actor.IsInsurer || actor.IsAssistanceProvider)) Forbid("Only evacuation coordinators may manage evacuations.");
    }

    private async Task<(MedicalEvacuation Evac, EmergencyCase Case, ActorScope Actor)> LoadAsync(Guid id, string permission)
    {
        var (c, actor) = await GetCaseForActionAsync(id, permission);
        var evac = (await _evacuations.GetListAsync(e => e.CaseId == c.Id, includeDetails: true)).OrderByDescending(e => e.RequestedAt).FirstOrDefault()
                   ?? throw new EntityNotFoundException(typeof(MedicalEvacuation), id);
        return (evac, c, actor);
    }

    private async Task<EvacuationDto> SaveAsync(MedicalEvacuation e, EmergencyCase c, ActorScope actor, string change, bool citizenUpdate = true)
    {
        await _evacuations.UpdateAsync(e, autoSave: true);
        if (citizenUpdate && c.CitizenId.HasValue)
        {
            await _notifications.NotifyCitizenAsync(NotificationTemplates.EvacuationUpdate, c.CitizenId.Value, new Dictionary<string, string?>
            {
                ["caseReference"] = c.ReferenceNumber,
                ["status"] = e.Status.ToString(),
                ["update"] = e.LatestUpdate ?? change
            }, c.Id, c.ReferenceNumber);
        }
        await _sla.MeetAsync(c, SlaAction.EvacuationUpdate, Clock.Now);
        await Workflow.SaveAsync(c, "Evacuation" + change);
        return await _views.MapEvacuationAsync(e, actor);
    }

    private async Task MoveAsync(MedicalEvacuation e, EmergencyCase c, EvacuationStatus to, string? reason, ActorScope actor)
    {
        var change = e.MoveTo(to);
        await Workflow.RecordTransitionAsync(c, change, reason, actor);
        c.ChangeEvacuationStatus(to);
    }

    [Authorize(MaakomPermissions.Evacuation.Default)]
    public async Task<EvacuationDto?> GetAsync(Guid id)
    {
        var (c, actor) = await GetVisibleCaseAsync(id);
        var evac = (await _evacuations.GetListAsync(e => e.CaseId == c.Id, includeDetails: true)).OrderByDescending(e => e.RequestedAt).FirstOrDefault();
        return evac is null ? null : await _views.MapEvacuationAsync(evac, actor);
    }

    /// <summary>Evacuation board: active evacuations visible to the caller.</summary>
    [Authorize(MaakomPermissions.Evacuation.Default)]
    public async Task<PagedResultDto<CaseSummaryDto>> GetBoardAsync(PagedResultRequestDto input, bool includeCompleted = false)
    {
        var actor = await GetActorAsync();
        var q = AccessPolicy.Filter(await CaseRepository.GetQueryableAsync(), actor).Where(c => c.EvacuationStatus != EvacuationStatus.NotRequired);
        if (!includeCompleted) q = q.Where(c => c.EvacuationStatus != EvacuationStatus.Completed && c.EvacuationStatus != EvacuationStatus.Cancelled);
        var total = await AsyncExecuter.CountAsync(q);
        var list = await AsyncExecuter.ToListAsync(q.OrderByDescending(c => c.Priority).ThenBy(c => c.ReportedAt).Skip(input.SkipCount).Take(input.MaxResultCount));
        return new PagedResultDto<CaseSummaryDto>(total, await _views.BuildSummariesAsync(list));
    }

    [Authorize(MaakomPermissions.Evacuation.Manage)]
    public async Task<EvacuationDto> RequestAsync(Guid id, RequestEvacuationInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Evacuation.Manage);
        EnsureCoordinator(actor);
        c.EnsureActive();
        var change = c.ChangeEvacuationStatus(EvacuationStatus.Requested);
        await Workflow.RecordTransitionAsync(c, change, input.Reason, actor);
        var evac = new MedicalEvacuation(GuidGenerator.Create(), c.Id, input.Reason, input.PlannedMode, input.MedicalEscortRequired, Clock.Now)
        {
            DepartureLocation = input.DepartureLocation ?? string.Join(", ", new[] { c.ReportedHospitalName, c.City }.Where(s => !string.IsNullOrWhiteSpace(s))),
            DepartureCountryCode = c.CountryCode,
            Destination = string.IsNullOrWhiteSpace(input.Destination) ? "Riyadh, Saudi Arabia" : input.Destination
        };
        evac.PublishUpdate("Evacuation requested; awaiting medical assessment.", Clock.Now);
        await _evacuations.InsertAsync(evac, autoSave: true);
        await Workflow.EnsureInProgressAsync(c, actor);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.EvacuationRequested, CaseVisibility.Citizen, actor);
        await _sla.StartAsync(c, SlaAction.EvacuationUpdate, Clock.Now);
        await _notifications.NotifyRoleAsync(NotificationTemplates.MedicalReviewRequested, MaakomRoles.MedicalReviewer, null,
            new Dictionary<string, string?> { ["caseReference"] = c.ReferenceNumber, ["country"] = c.CountryCode }, c.Id, c.ReferenceNumber);
        await _notifications.NotifyRoleAsync(NotificationTemplates.EvacuationUpdate, MaakomRoles.MedicalEvacuationCoordinator, null,
            new Dictionary<string, string?> { ["caseReference"] = c.ReferenceNumber, ["status"] = "Requested", ["update"] = input.Reason }, c.Id, c.ReferenceNumber);
        await Audit.LogAsync(actor, "Evacuation.Requested", nameof(MedicalEvacuation), evac.Id, c.Id, $"mode={input.PlannedMode}");
        return await SaveAsync(evac, c, actor, "Requested");
    }

    /// <summary>Starts the medical assessment (moves to MedicalReview).</summary>
    [Authorize(MaakomPermissions.Evacuation.Default)]
    public async Task<EvacuationDto> StartMedicalReviewAsync(Guid id)
    {
        var (e, c, actor) = await LoadAsync(id, MaakomPermissions.Evacuation.Default);
        if (!(actor.IsMedicalReviewer || actor.IsNationalOperations)) Forbid();
        await MoveAsync(e, c, EvacuationStatus.MedicalReview, "Medical assessment started", actor);
        e.StartMedicalAssessment();
        e.PublishUpdate("Medical assessment in progress.", Clock.Now);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.MedicalAssessmentStarted, CaseVisibility.Citizen, actor);
        await Audit.LogAsync(actor, "Evacuation.MedicalReviewStarted", nameof(MedicalEvacuation), e.Id, c.Id);
        return await SaveAsync(e, c, actor, "MedicalReview");
    }

    /// <summary>Records a clinician's fit-to-fly decision. Restricted to the MedicalReviewer role.</summary>
    [Authorize(MaakomPermissions.Evacuation.MedicalClearance)]
    public async Task<EvacuationDto> RecordClearanceAsync(Guid id, RecordClearanceInput input)
    {
        var (e, c, actor) = await LoadAsync(id, MaakomPermissions.Evacuation.MedicalClearance);
        if (!actor.IsMedicalReviewer) throw new BusinessException(MaakomErrorCodes.ClinicalAuthorityRequired);
        if (e.Status == EvacuationStatus.Requested)
        {
            await MoveAsync(e, c, EvacuationStatus.MedicalReview, "Medical assessment", actor);
            e.StartMedicalAssessment();
        }
        Require(e.Status == EvacuationStatus.MedicalReview, "A clearance can only be recorded during medical review.");
        e.RecordFitToFly(input.Decision);
        await _clearances.InsertAsync(new MedicalClearance(GuidGenerator.Create(), e.Id, c.Id, input.Decision, input.ClinicianName,
            input.AssessedAt?.ToUniversalTime() ?? Clock.Now, actor.UserId!.Value)
        {
            ClinicianLicense = input.ClinicianLicense,
            ClinicianOrganization = input.ClinicianOrganization,
            Conditions = input.Conditions,
            Notes = input.Notes,
            DocumentAttachmentId = input.DocumentAttachmentId
        });
        var decisionText = input.Decision switch
        {
            FitToFlyDecision.FitToFly => "Fit to fly",
            FitToFlyDecision.FitToFlyWithMedicalEscort => "Fit to fly with medical escort",
            _ => "Not fit to fly at this time"
        };
        e.PublishUpdate($"Medical clearance recorded: {decisionText}.", Clock.Now);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.MedicalClearanceCompleted, CaseVisibility.Citizen, actor,
            $"{decisionText} – decision by {input.ClinicianName} (recorded by authorised medical reviewer)");
        await TryApproveAsync(e, c, actor);
        await Audit.LogAsync(actor, "Evacuation.ClearanceRecorded", nameof(MedicalEvacuation), e.Id, c.Id, $"decision={input.Decision}; clinician={input.ClinicianName}");
        return await SaveAsync(e, c, actor, "Clearance");
    }

    [Authorize(MaakomPermissions.Evacuation.FinancialApproval)]
    public async Task<EvacuationDto> RecordFinancialApprovalAsync(Guid id, FinancialApprovalInput input)
    {
        var (e, c, actor) = await LoadAsync(id, MaakomPermissions.Evacuation.FinancialApproval);
        var insurerOfCase = actor.IsInsurer && c.InsuranceCompanyId == actor.InsuranceCompanyId;
        if (!(insurerOfCase || actor.HasRole(MaakomRoles.ExceptionalCoverageApprover))) Forbid("Only the case insurer or an authorised approver can record financial approval.");
        Require(e.IsActive, "The evacuation is not active.");
        e.RecordFinancialApproval(input.Status, input.Reference, actor.Name, Clock.Now);
        e.PublishUpdate($"Financial decision recorded: {input.Status}.", Clock.Now);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.EvacuationFinancialApproval, CaseVisibility.Partner, actor, $"{input.Status} {input.Reference} {input.Note}".Trim());
        await TryApproveAsync(e, c, actor);
        await Audit.LogAsync(actor, "Evacuation.FinancialDecision", nameof(MedicalEvacuation), e.Id, c.Id, $"status={input.Status}; ref={input.Reference}", input.Note);
        return await SaveAsync(e, c, actor, "Financial", citizenUpdate: false);
    }

    private async Task TryApproveAsync(MedicalEvacuation e, EmergencyCase c, ActorScope actor)
    {
        if (e.Status == EvacuationStatus.MedicalReview && e.MissingPrerequisitesFor(EvacuationStatus.Approved).Count == 0)
        {
            await MoveAsync(e, c, EvacuationStatus.Approved, "Clinical clearance and financial approval recorded", actor);
            e.PublishUpdate("Medical evacuation approved; transport planning in progress.", Clock.Now);
            await Workflow.AddTimelineAsync(c, TimelineCatalog.EvacuationApproved, CaseVisibility.Citizen, actor);
        }
    }

    [Authorize(MaakomPermissions.Evacuation.Manage)]
    public async Task<EvacuationDto> AssignProviderAsync(Guid id, AssignEvacuationProviderInput input)
    {
        var (e, c, actor) = await LoadAsync(id, MaakomPermissions.Evacuation.Manage);
        EnsureCoordinator(actor);
        var provider = await _providers.GetAsync(input.TransportProviderId);
        Require(provider.IsActive, "The transport provider is not active.");
        e.AssignProvider(provider.Id, input.ProviderReference);
        e.PublishUpdate($"Evacuation provider assigned: {provider.NameEn}.", Clock.Now);
        await _outbox.EnqueueAsync(OutboxEventTypes.EvacuationProviderRequested, new EvacuationProviderRequest(provider.Code, c.Id, c.ReferenceNumber,
            e.PlannedMode.ToString(), e.DepartureLocation ?? c.CountryCode, e.Destination, e.MedicalEscortRequired), c.Id);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.EvacuationProviderAssigned, CaseVisibility.Citizen, actor, provider.NameEn, provider.NameAr);
        await Audit.LogAsync(actor, "Evacuation.ProviderAssigned", nameof(MedicalEvacuation), e.Id, c.Id, $"provider={provider.Code}");
        return await SaveAsync(e, c, actor, "Provider");
    }

    [Authorize(MaakomPermissions.Evacuation.Manage)]
    public async Task<EvacuationDto> ConfirmReceivingHospitalAsync(Guid id, ConfirmReceivingHospitalInput input)
    {
        var (e, c, actor) = await LoadAsync(id, MaakomPermissions.Evacuation.Manage);
        EnsureCoordinator(actor);
        var hospital = await _hospitals.GetAsync(input.HospitalId);
        Require(hospital.CountryCode == MaakomConsts.HomeCountryCode, "The receiving hospital must be in Saudi Arabia.");
        e.ConfirmReceivingHospital(hospital.Id, Clock.Now);
        e.Destination = $"{hospital.NameEn}, {hospital.City}";
        e.PublishUpdate($"Receiving hospital confirmed: {hospital.NameEn}.", Clock.Now);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.ReceivingHospitalConfirmed, CaseVisibility.Citizen, actor, hospital.NameEn, hospital.NameAr);
        await Audit.LogAsync(actor, "Evacuation.ReceivingHospitalConfirmed", nameof(MedicalEvacuation), e.Id, c.Id, $"hospital={hospital.Code}");
        return await SaveAsync(e, c, actor, "ReceivingHospital");
    }

    [Authorize(MaakomPermissions.Evacuation.Manage)]
    public async Task<EvacuationDto> AddSegmentAsync(Guid id, AddSegmentInput input)
    {
        var (e, c, actor) = await LoadAsync(id, MaakomPermissions.Evacuation.Manage);
        EnsureCoordinator(actor);
        if (input.ScheduledDeparture.HasValue && input.ScheduledArrival.HasValue)
            Require(input.ScheduledArrival > input.ScheduledDeparture, "Arrival must be after departure.");
        var seg = e.AddSegment(GuidGenerator.Create(), input.Mode, input.FromLocation, input.FromCountryCode, input.ToLocation, input.ToCountryCode,
            input.ScheduledDeparture?.ToUniversalTime(), input.ScheduledArrival?.ToUniversalTime(), input.TransportReference, input.MedicalEscort);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.EvacuationSegmentAdded, CaseVisibility.Citizen, actor,
            $"{seg.Sequence}. {input.Mode}: {input.FromLocation} ({input.FromCountryCode}) → {input.ToLocation} ({input.ToCountryCode})");
        await Audit.LogAsync(actor, "Evacuation.SegmentAdded", nameof(MedicalEvacuation), e.Id, c.Id, $"seq={seg.Sequence}; mode={input.Mode}");
        return await SaveAsync(e, c, actor, "Segment", citizenUpdate: false);
    }

    [Authorize(MaakomPermissions.Evacuation.Manage)]
    public async Task<EvacuationDto> UpdateSegmentAsync(Guid id, Guid segmentId, SegmentProgressInput input)
    {
        var (e, c, actor) = await LoadAsync(id, MaakomPermissions.Evacuation.Manage);
        EnsureCoordinator(actor);
        var seg = e.Segments.FirstOrDefault(s => s.Id == segmentId) ?? throw new EntityNotFoundException(typeof(EvacuationSegment), segmentId);
        seg.Status = input.Status;
        if (input.Status == EvacuationSegmentStatus.InProgress) seg.ActualDeparture ??= Clock.Now;
        if (input.Status == EvacuationSegmentStatus.Completed) seg.ActualArrival ??= Clock.Now;
        e.RecalculateEstimates();
        e.PublishUpdate($"Segment {seg.Sequence} ({seg.FromLocation} → {seg.ToLocation}): {input.Status}.", Clock.Now);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.EvacuationUpdate, CaseVisibility.Citizen, actor, e.LatestUpdate);
        await Audit.LogAsync(actor, "Evacuation.SegmentUpdated", nameof(MedicalEvacuation), e.Id, c.Id, $"seq={seg.Sequence}; status={input.Status}");
        return await SaveAsync(e, c, actor, "SegmentProgress");
    }

    [Authorize(MaakomPermissions.Evacuation.Manage)]
    public async Task<EvacuationDto> ScheduleAsync(Guid id)
    {
        var (e, c, actor) = await LoadAsync(id, MaakomPermissions.Evacuation.Manage);
        EnsureCoordinator(actor);
        var missing = e.MissingPrerequisitesFor(EvacuationStatus.Scheduled);
        if (missing.Count > 0) throw new BusinessException(MaakomErrorCodes.EvacuationPrerequisitesMissing).WithData("missing", string.Join(", ", missing));
        await MoveAsync(e, c, EvacuationStatus.Scheduled, "Transport planned", actor);
        e.MarkSegmentsScheduled();
        e.PublishUpdate($"Evacuation scheduled. Estimated departure {e.EstimatedDeparture:yyyy-MM-dd HH:mm} UTC.", Clock.Now);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.EvacuationScheduled, CaseVisibility.Citizen, actor, e.LatestUpdate);
        await Audit.LogAsync(actor, "Evacuation.Scheduled", nameof(MedicalEvacuation), e.Id, c.Id);
        return await SaveAsync(e, c, actor, "Scheduled");
    }

    /// <summary>Records operational milestones (pickup, transfer, in transit, arrival in KSA, handover, completion).</summary>
    [Authorize(MaakomPermissions.Evacuation.Manage)]
    public async Task<EvacuationDto> RecordProgressAsync(Guid id, EvacuationProgressInput input)
    {
        var (e, c, actor) = await LoadAsync(id, MaakomPermissions.Evacuation.Manage);
        EnsureCoordinator(actor);
        await ApplyProgressAsync(e, c, actor, input.Milestone, input.Note);
        return await SaveAsync(e, c, actor, input.Milestone.ToString());
    }

    [RemoteService(false)]
    public async Task ApplyProgressAsync(MedicalEvacuation e, EmergencyCase c, ActorScope actor, EvacuationMilestone milestone, string? note)
    {
        switch (milestone)
        {
            case EvacuationMilestone.PatientPickedUp:
            case EvacuationMilestone.TransferredToDeparture:
            case EvacuationMilestone.InTransit:
                if (e.Status == EvacuationStatus.Scheduled) await MoveAsync(e, c, EvacuationStatus.InTransit, milestone.ToString(), actor);
                Require(e.Status == EvacuationStatus.InTransit, "The evacuation must be scheduled first.");
                break;
            case EvacuationMilestone.ArrivedInSaudiArabia:
                await MoveAsync(e, c, EvacuationStatus.Arrived, note, actor);
                break;
            case EvacuationMilestone.ReceivingHospitalHandover:
                Require(e.Status == EvacuationStatus.Arrived, "Handover requires arrival in Saudi Arabia.");
                break;
            case EvacuationMilestone.Completed:
                if (e.HandoverAt is null) e.RecordMilestone(EvacuationMilestone.ReceivingHospitalHandover, Clock.Now);
                await MoveAsync(e, c, EvacuationStatus.Completed, note, actor);
                await _sla.CancelActionAsync(c.Id, SlaAction.EvacuationUpdate);
                break;
            default:
                throw new BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", "Unsupported milestone for progress update.");
        }
        e.RecordMilestone(milestone, Clock.Now);
        var (type, text) = milestone switch
        {
            EvacuationMilestone.PatientPickedUp => (TimelineCatalog.PatientPickedUp, "Patient picked up by the evacuation team."),
            EvacuationMilestone.TransferredToDeparture => (TimelineCatalog.EvacuationInTransit, "Patient transferred to the departure location."),
            EvacuationMilestone.InTransit => (TimelineCatalog.EvacuationInTransit, "Patient in transit to Saudi Arabia."),
            EvacuationMilestone.ArrivedInSaudiArabia => (TimelineCatalog.ArrivedInSaudiArabia, "Patient arrived in Saudi Arabia."),
            EvacuationMilestone.ReceivingHospitalHandover => (TimelineCatalog.ReceivingHospitalHandover, "Handover to the receiving hospital completed."),
            _ => (TimelineCatalog.EvacuationCompleted, "Medical evacuation completed.")
        };
        e.PublishUpdate(string.IsNullOrWhiteSpace(note) ? text : $"{text} {note}", Clock.Now);
        await Workflow.AddTimelineAsync(c, type, CaseVisibility.Citizen, actor, e.LatestUpdate);
        await Audit.LogAsync(actor, "Evacuation.Milestone", nameof(MedicalEvacuation), e.Id, c.Id, $"milestone={milestone}");
    }

    [Authorize(MaakomPermissions.Evacuation.Manage)]
    public async Task<EvacuationDto> PublishUpdateAsync(Guid id, EvacuationUpdateInput input)
    {
        var (e, c, actor) = await LoadAsync(id, MaakomPermissions.Evacuation.Manage);
        EnsureCoordinator(actor);
        if (input.EstimatedDeparture.HasValue) e.EstimatedDeparture = input.EstimatedDeparture.Value.ToUniversalTime();
        if (input.EstimatedArrival.HasValue) e.EstimatedArrival = input.EstimatedArrival.Value.ToUniversalTime();
        e.PublishUpdate(input.Update, Clock.Now);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.EvacuationUpdate, CaseVisibility.Citizen, actor, input.Update);
        await Audit.LogAsync(actor, "Evacuation.UpdatePublished", nameof(MedicalEvacuation), e.Id, c.Id);
        return await SaveAsync(e, c, actor, "Update");
    }

    [Authorize(MaakomPermissions.Evacuation.Manage)]
    public async Task<EvacuationDto> CancelAsync(Guid id, ReasonInput input)
    {
        var (e, c, actor) = await LoadAsync(id, MaakomPermissions.Evacuation.Manage);
        EnsureCoordinator(actor);
        await MoveAsync(e, c, EvacuationStatus.Cancelled, input.Reason, actor);
        e.SetCancellation(input.Reason);
        e.PublishUpdate("Medical evacuation cancelled.", Clock.Now);
        await _sla.CancelActionAsync(c.Id, SlaAction.EvacuationUpdate);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.EvacuationCancelled, CaseVisibility.Citizen, actor, input.Reason);
        await Audit.LogAsync(actor, "Evacuation.Cancelled", nameof(MedicalEvacuation), e.Id, c.Id, null, input.Reason);
        return await SaveAsync(e, c, actor, "Cancelled");
    }

    [Authorize(MaakomPermissions.Evacuation.Default)]
    public async Task<List<Admin.TransportProviderDto>> GetProvidersAsync()
    {
        return (await _providers.GetListAsync(p => p.IsActive)).OrderBy(p => p.NameEn).Select(p => new Admin.TransportProviderDto
        {
            Id = p.Id, Code = p.Code, NameEn = p.NameEn, NameAr = p.NameAr, Type = p.Type, CountriesServed = p.CountriesServed,
            Phone = p.Phone, IsActive = p.IsActive, IsFictional = p.IsFictional
        }).ToList();
    }
}
