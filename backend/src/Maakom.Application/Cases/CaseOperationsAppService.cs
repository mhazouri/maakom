using Maakom.Citizens;
using Maakom.Common;
using Maakom.Embassies;
using Maakom.Insurance;
using Maakom.Integration;
using Maakom.Integrations;
using Maakom.Notifications;
using Maakom.Organizations;
using Maakom.Permissions;
using Maakom.Security;
using Maakom.Sla;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;

namespace Maakom.Cases;

/// <summary>National Operations Centre actions on an emergency case. All transitions are validated by the domain state machines.</summary>
[Authorize]
public class CaseOperationsAppService : MaakomAppService
{
    private readonly CaseViewBuilder _views;
    private readonly IRepository<CaseAssignment, Guid> _assignments;
    private readonly IRepository<CaseNote, Guid> _notes;
    private readonly IRepository<CaseLocation, Guid> _locations;
    private readonly IRepository<Escalation, Guid> _escalations;
    private readonly IRepository<Citizen, Guid> _citizens;
    private readonly IRepository<CitizenCoverage, Guid> _coverages;
    private readonly IRepository<InsuranceCompany, Guid> _insurers;
    private readonly IRepository<Embassy, Guid> _embassies;
    private readonly IRepository<Organization, Guid> _organizations;
    private readonly IIdentityUserRepository _users;
    private readonly CoverageManager _coverage;
    private readonly SlaManager _sla;
    private readonly NotificationManager _notifications;
    private readonly OutboxWriter _outbox;
    private readonly IInsuranceEligibilityProvider _eligibility;
    private readonly IRequestContext _request;

    public CaseOperationsAppService(
        CaseViewBuilder views,
        IRepository<CaseAssignment, Guid> assignments,
        IRepository<CaseNote, Guid> notes,
        IRepository<CaseLocation, Guid> locations,
        IRepository<Escalation, Guid> escalations,
        IRepository<Citizen, Guid> citizens,
        IRepository<CitizenCoverage, Guid> coverages,
        IRepository<InsuranceCompany, Guid> insurers,
        IRepository<Embassy, Guid> embassies,
        IRepository<Organization, Guid> organizations,
        IIdentityUserRepository users,
        CoverageManager coverage,
        SlaManager sla,
        NotificationManager notifications,
        OutboxWriter outbox,
        IInsuranceEligibilityProvider eligibility,
        IRequestContext request)
    {
        _views = views;
        _assignments = assignments;
        _notes = notes;
        _locations = locations;
        _escalations = escalations;
        _citizens = citizens;
        _coverages = coverages;
        _insurers = insurers;
        _embassies = embassies;
        _organizations = organizations;
        _users = users;
        _coverage = coverage;
        _sla = sla;
        _notifications = notifications;
        _outbox = outbox;
        _eligibility = eligibility;
        _request = request;
    }

    private async Task<CaseDetailDto> DetailAsync(EmergencyCase c, ActorScope actor) => await _views.BuildDetailAsync(c, actor);

    private async Task NotifyCitizenStatusAsync(EmergencyCase c, string template, Dictionary<string, string?>? extra = null)
    {
        if (c.CitizenId is null) return;
        var data = new Dictionary<string, string?> { ["caseReference"] = c.ReferenceNumber, ["status"] = c.Status.ToString() };
        if (extra is not null) foreach (var kv in extra) data[kv.Key] = kv.Value;
        await _notifications.NotifyCitizenAsync(template, c.CitizenId.Value, data, c.Id, c.ReferenceNumber);
    }

    private static void EnsureOperations(ActorScope actor)
    {
        if (!actor.IsNationalOperations) Forbid("Only the National Operations Centre can perform this action.");
    }

    [Authorize(MaakomPermissions.Cases.Acknowledge)]
    public async Task<CaseDetailDto> AcknowledgeAsync(Guid id)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Cases.Acknowledge);
        EnsureOperations(actor);
        await Workflow.ChangeCaseStatusAsync(c, EmergencyCaseStatus.Acknowledged, null, actor);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.Acknowledged, CaseVisibility.Citizen, actor);
        await NotifyCitizenStatusAsync(c, NotificationTemplates.CaseStatusUpdate, new() { ["statusEn"] = "acknowledged", ["statusAr"] = "تم تأكيد الاستلام" });
        await Audit.LogAsync(actor, "Case.Acknowledged", nameof(EmergencyCase), c.Id, c.Id);
        await Workflow.SaveAsync(c, "Acknowledged");
        return await DetailAsync(c, actor);
    }

    /// <summary>Assigns or reassigns the case officer (reassignment keeps a full history).</summary>
    [Authorize(MaakomPermissions.Cases.Assign)]
    public async Task<CaseDetailDto> AssignAsync(Guid id, AssignCaseInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Cases.Assign);
        EnsureOperations(actor);
        c.EnsureActive();
        var officer = await _users.FindAsync(input.OfficerUserId) ?? throw new EntityNotFoundException(typeof(IdentityUser), input.OfficerUserId);
        var officerRoles = await _users.GetRoleNamesAsync(officer.Id);
        Require(officerRoles.Any(r => r is MaakomRoles.OperationsOfficer or MaakomRoles.OperationsSupervisor or MaakomRoles.MedicalEvacuationCoordinator),
            "The selected user is not an operations officer.");
        var officerName = $"{officer.Name} {officer.Surname}".Trim();
        var isReassignment = c.AssignedOfficerId.HasValue;
        if (isReassignment && c.AssignedOfficerId == officer.Id) return await DetailAsync(c, actor);

        foreach (var current in await _assignments.GetListAsync(a => a.CaseId == c.Id && a.IsCurrent))
        {
            current.IsCurrent = false;
            current.EndedAt = Clock.Now;
            await _assignments.UpdateAsync(current);
        }
        await _assignments.InsertAsync(new CaseAssignment(GuidGenerator.Create(), c.Id, officer.Id, officerName, Clock.Now)
        {
            AssignedByUserId = actor.UserId, AssignedByName = actor.Name, Reason = input.Reason
        });

        c.AssignOfficer(officer.Id, officerName, Clock.Now);
        if (c.Status is EmergencyCaseStatus.New or EmergencyCaseStatus.Acknowledged)
        {
            await Workflow.ChangeCaseStatusAsync(c, EmergencyCaseStatus.Assigned, input.Reason, actor);
        }
        await Workflow.AddTimelineAsync(c, isReassignment ? TimelineCatalog.Reassigned : TimelineCatalog.Assigned,
            CaseVisibility.Citizen, actor, $"Case officer: {officerName}", $"مسؤول الحالة: {officerName}");
        await _notifications.NotifyUsersAsync(NotificationTemplates.CaseAssignedToOfficer, [officer.Id],
            new Dictionary<string, string?> { ["caseReference"] = c.ReferenceNumber, ["priority"] = c.Priority.ToString(), ["country"] = c.CountryCode }, c.Id, c.ReferenceNumber);
        await NotifyCitizenStatusAsync(c, NotificationTemplates.CaseAssigned, new() { ["officer"] = officerName });
        await Audit.LogAsync(actor, isReassignment ? "Case.Reassigned" : "Case.Assigned", nameof(EmergencyCase), c.Id, c.Id, $"officer={officerName}", input.Reason);
        await Workflow.SaveAsync(c, "Assigned");
        return await DetailAsync(c, actor);
    }

    /// <summary>Supervisor escalation (manual). SLA breaches create escalations automatically.</summary>
    [Authorize(MaakomPermissions.Cases.Escalate)]
    public async Task<EscalationDto> EscalateAsync(Guid id, ReasonInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Cases.Escalate);
        EnsureOperations(actor);
        var e = new Escalation(GuidGenerator.Create(), c.Id, EscalationType.Manual, input.Reason, Clock.Now)
        {
            RaisedByUserId = actor.UserId,
            TargetRole = MaakomRoles.OperationsSupervisor
        };
        await _escalations.InsertAsync(e);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.Escalated, CaseVisibility.Internal, actor, input.Reason);
        await _notifications.NotifyRoleAsync(NotificationTemplates.Escalation, MaakomRoles.OperationsSupervisor, null,
            new Dictionary<string, string?> { ["caseReference"] = c.ReferenceNumber, ["reason"] = input.Reason }, c.Id, c.ReferenceNumber);
        await Audit.LogAsync(actor, "Case.Escalated", nameof(EmergencyCase), c.Id, c.Id, null, input.Reason);
        await Workflow.SaveAsync(c, "Escalated", CaseVisibility.Internal);
        return CaseViewBuilder.MapEscalation(e, c.ReferenceNumber);
    }

    [Authorize(MaakomPermissions.Cases.Escalate)]
    public async Task<EscalationDto> ResolveEscalationAsync(Guid id, ReasonInput input)
    {
        var e = await _escalations.GetAsync(id);
        var (c, actor) = await GetCaseForActionAsync(e.CaseId, MaakomPermissions.Cases.Escalate);
        EnsureOperations(actor);
        e.Status = EscalationStatus.Resolved;
        e.AcknowledgedAt ??= Clock.Now;
        e.AcknowledgedByUserId ??= actor.UserId;
        e.ResolvedAt = Clock.Now;
        e.ResolutionNotes = input.Reason;
        await _escalations.UpdateAsync(e);
        await Audit.LogAsync(actor, "Escalation.Resolved", nameof(Escalation), e.Id, c.Id, null, input.Reason);
        await Workflow.PublishChangedAsync(c, "EscalationResolved", CaseVisibility.Internal);
        return CaseViewBuilder.MapEscalation(e, c.ReferenceNumber);
    }

    [Authorize(MaakomPermissions.Cases.Update)]
    public async Task<CaseDetailDto> UpdateDetailsAsync(Guid id, UpdateCaseDetailsInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Cases.Update);
        EnsureOperations(actor);
        c.ConcurrencyStamp = input.ConcurrencyStamp; // optimistic concurrency: stale edits are rejected with 409
        c.Category = input.Category;
        c.Description = input.Description;
        c.City = input.City;
        c.LocationText = input.LocationText;
        c.AlternativePhone = input.AlternativePhone;
        c.ReportedHospitalName = input.ReportedHospitalName;
        c.PatientPassportNumber = input.PatientPassportNumber;
        c.ExternalInsurerReference = input.ExternalInsurerReference;
        c.ExternalAssistanceReference = input.ExternalAssistanceReference;
        await Workflow.EnsureInProgressAsync(c, actor);
        await Audit.LogAsync(actor, "Case.DetailsUpdated", nameof(EmergencyCase), c.Id, c.Id, $"category={c.Category}");
        await Workflow.SaveAsync(c, "DetailsUpdated", CaseVisibility.Internal);
        return await DetailAsync(c, actor);
    }

    [Authorize(MaakomPermissions.Cases.Update)]
    public async Task<CaseDetailDto> ChangePriorityAsync(Guid id, ChangePriorityInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Cases.Update);
        EnsureOperations(actor);
        c.EnsureActive();
        var previous = c.Priority;
        if (previous == input.Priority) return await DetailAsync(c, actor);
        c.SetPriority(input.Priority);
        await _sla.OnPriorityChangedAsync(c, Clock.Now);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.PriorityChanged, CaseVisibility.Internal, actor, $"{previous} → {input.Priority}: {input.Reason}");
        await Audit.LogAsync(actor, "Case.PriorityChanged", nameof(EmergencyCase), c.Id, c.Id, $"{previous}->{input.Priority}", input.Reason);
        await Workflow.SaveAsync(c, "PriorityChanged", CaseVisibility.Internal);
        return await DetailAsync(c, actor);
    }

    /// <summary>Location update: by operations, or by the citizen owner when they opted in to in-case location sharing.</summary>
    [Authorize(MaakomPermissions.Cases.Default)]
    public async Task<CaseDetailDto> UpdateLocationAsync(Guid id, UpdateLocationInput input)
    {
        var (c, actor) = await GetVisibleCaseAsync(id);
        c.EnsureActive();
        var source = CaseLocationSource.Operations;
        if (AccessPolicy.IsCaseOwner(c, actor))
        {
            var citizen = await _citizens.GetAsync(actor.CitizenId!.Value);
            if (input.Latitude.HasValue && citizen.LocationSharing != LocationSharingPreference.DuringActiveCase)
            {
                throw new BusinessException(MaakomErrorCodes.LocationSharingDisabled);
            }
            source = input.Latitude.HasValue ? CaseLocationSource.Gps : CaseLocationSource.Manual;
        }
        else
        {
            await AuthorizationService.CheckAsync(MaakomPermissions.Cases.Update);
            EnsureOperations(actor);
        }
        c.SetLocation(input.Latitude ?? c.Latitude, input.Longitude ?? c.Longitude, input.AccuracyMeters, input.Text, input.City);
        await _locations.InsertAsync(new CaseLocation(GuidGenerator.Create(), c.Id, input.Latitude, input.Longitude, input.AccuracyMeters, input.Text, source, Clock.Now)
        {
            ReportedByUserId = actor.UserId
        });
        await Workflow.AddTimelineAsync(c, TimelineCatalog.LocationUpdated, CaseVisibility.Partner, actor, input.Text);
        await Audit.LogAsync(actor, "Case.LocationUpdated", nameof(EmergencyCase), c.Id, c.Id, $"source={source}");
        await Workflow.SaveAsync(c, "LocationUpdated", CaseVisibility.Partner);
        return await DetailAsync(c, actor);
    }

    [Authorize(MaakomPermissions.Cases.Update)]
    public async Task<CaseDetailDto> RecordCitizenContactAsync(Guid id, CitizenContactInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Cases.Update);
        EnsureOperations(actor);
        c.EnsureActive();
        c.RecordCitizenContact(Clock.Now);
        await _sla.MeetAsync(c, SlaAction.InitialCitizenContact, Clock.Now);
        await Workflow.EnsureInProgressAsync(c, actor);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.CitizenContacted, input.ShareWithCitizen ? CaseVisibility.Citizen : CaseVisibility.Internal, actor,
            $"Via {input.Channel}. {(input.ShareWithCitizen ? input.Summary : "")}".Trim());
        await _notes.InsertAsync(new CaseNote(GuidGenerator.Create(), c.Id, $"[{input.Channel}] {input.Summary}", CaseVisibility.Internal) { AuthorName = actor.Name });
        await Audit.LogAsync(actor, "Case.CitizenContacted", nameof(EmergencyCase), c.Id, c.Id, $"channel={input.Channel}");
        await Workflow.SaveAsync(c, "CitizenContacted");
        return await DetailAsync(c, actor);
    }

    [Authorize(MaakomPermissions.Cases.Update)]
    public async Task<CaseDetailDto> RequestDocumentsAsync(Guid id, RequestDocumentsInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Cases.Update);
        EnsureOperations(actor);
        c.EnsureActive();
        await Workflow.EnsureInProgressAsync(c, actor);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.DocumentRequested, input.FromCitizen ? CaseVisibility.Citizen : CaseVisibility.Partner, actor,
            input.Documents, input.Documents);
        if (input.FromCitizen) await NotifyCitizenStatusAsync(c, NotificationTemplates.DocumentRequested, new() { ["documents"] = input.Documents });
        await Audit.LogAsync(actor, "Case.DocumentsRequested", nameof(EmergencyCase), c.Id, c.Id);
        await Workflow.SaveAsync(c, "DocumentsRequested");
        return await DetailAsync(c, actor);
    }

    /// <summary>Adds a note. Internal notes are visible to operations only; citizen-visible notes appear on the citizen timeline.</summary>
    [Authorize(MaakomPermissions.Cases.Default)]
    public async Task<CaseNoteDto> AddNoteAsync(Guid id, AddNoteInput input)
    {
        var (c, actor) = await GetVisibleCaseAsync(id);
        if (actor.IsCitizen) Forbid();
        if (input.Visibility == CaseVisibility.Internal && !actor.SeesAllCases) Forbid("Only the operations centre can write internal notes.");
        if (actor.SeesAllCases) await AuthorizationService.CheckAsync(MaakomPermissions.Cases.ViewInternal);
        if (actor.HasRole(MaakomRoles.Auditor) || actor.HasRole(MaakomRoles.GovernanceReviewer)) Forbid("Oversight roles are read-only.");

        var note = new CaseNote(GuidGenerator.Create(), c.Id, input.Text.Trim(), input.Visibility)
        {
            AuthorName = actor.Name,
            AuthorOrganizationId = actor.OrganizationId
        };
        await _notes.InsertAsync(note);
        if (input.Visibility == CaseVisibility.Citizen)
        {
            await Workflow.AddTimelineAsync(c, TimelineCatalog.OperationalUpdate, CaseVisibility.Citizen, actor, input.Text, input.Text);
            await NotifyCitizenStatusAsync(c, NotificationTemplates.CaseStatusUpdate, new() { ["statusEn"] = "updated", ["statusAr"] = "تم التحديث" });
        }
        await Audit.LogAsync(actor, "Case.NoteAdded", nameof(CaseNote), note.Id, c.Id, $"visibility={input.Visibility}");
        await Workflow.SaveAsync(c, "NoteAdded", input.Visibility);
        return new CaseNoteDto { Id = note.Id, Text = note.Text, Visibility = note.Visibility, AuthorName = note.AuthorName, CreationTime = Clock.Now };
    }

    /// <summary>Runs the coverage eligibility check (programme registry + insurer eligibility service). A recommendation recorded by the officer.</summary>
    [Authorize(MaakomPermissions.Cases.VerifyCoverage)]
    public async Task<CaseDetailDto> VerifyCoverageAsync(Guid id)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Cases.VerifyCoverage);
        EnsureOperations(actor);
        var decision = await _coverage.EvaluateForCaseAsync(c);
        var status = decision.Decision;
        var reason = decision.ReasonEn;

        if (status == CoverageVerificationStatus.Eligible && decision.Insurer is not null && c.CitizenId.HasValue)
        {
            var citizen = await _citizens.GetAsync(c.CitizenId.Value);
            var result = await _eligibility.CheckEligibilityAsync(new EligibilityRequest(decision.Insurer.Code, decision.Coverage?.CertificateNumber,
                    citizen.NationalId, c.ReportedAt, c.CountryCode, c.Category.ToString(), c.ReferenceNumber),
                new IntegrationContext($"elig-{c.Id}-{Clock.Now.Ticks}", _request.CorrelationId ?? c.Id.ToString()));
            if (result.IsSuccess && result.Value!.Decision.Equals("Ineligible", StringComparison.OrdinalIgnoreCase))
            {
                status = CoverageVerificationStatus.Ineligible;
                reason = $"Insurer eligibility service: {result.Value.Reason}";
            }
            else if (!result.IsSuccess)
            {
                reason += $" (Insurer confirmation unavailable: {result.Error}; decision based on the programme registry.)";
            }
        }

        if (c.CoverageStatus != status)
        {
            var change = c.ChangeCoverageStatus(status, reason);
            await Workflow.RecordTransitionAsync(c, change, reason, actor);
        }
        if (decision.Coverage is not null) c.LinkCoverage(decision.Coverage.Id);
        await Workflow.EnsureInProgressAsync(c, actor);
        var type = status switch
        {
            CoverageVerificationStatus.Eligible => TimelineCatalog.CoverageEligible,
            CoverageVerificationStatus.Ineligible => TimelineCatalog.CoverageIneligible,
            _ => TimelineCatalog.CoverageUnderReview
        };
        await Workflow.AddTimelineAsync(c, type, CaseVisibility.Citizen, actor,
            status == CoverageVerificationStatus.Ineligible ? "Your emergency is still being handled while coverage is reviewed." : decision.Coverage?.CertificateNumber,
            status == CoverageVerificationStatus.Ineligible ? "يستمر التعامل مع حالتك الطارئة أثناء مراجعة التغطية." : decision.Coverage?.CertificateNumber);
        await Audit.LogAsync(actor, "Case.CoverageVerified", nameof(EmergencyCase), c.Id, c.Id, $"decision={status}", reason);
        await Workflow.SaveAsync(c, "CoverageVerified");
        return await DetailAsync(c, actor);
    }

    [Authorize(MaakomPermissions.Cases.VerifyCoverage)]
    public async Task<CaseDetailDto> SetCoverageDecisionAsync(Guid id, CoverageDecisionInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Cases.VerifyCoverage);
        EnsureOperations(actor);
        if (input.Decision == CoverageVerificationStatus.ExceptionalApproval)
        {
            Forbid("Exceptional approval can only be granted through the exceptional coverage workflow.");
        }
        var change = c.ChangeCoverageStatus(input.Decision, input.Reason);
        await Workflow.RecordTransitionAsync(c, change, input.Reason, actor);
        await Workflow.EnsureInProgressAsync(c, actor);
        var type = input.Decision switch
        {
            CoverageVerificationStatus.Eligible => TimelineCatalog.CoverageEligible,
            CoverageVerificationStatus.Ineligible => TimelineCatalog.CoverageIneligible,
            _ => TimelineCatalog.CoverageUnderReview
        };
        await Workflow.AddTimelineAsync(c, type, CaseVisibility.Partner, actor, input.Reason);
        await Audit.LogAsync(actor, "Case.CoverageDecision", nameof(EmergencyCase), c.Id, c.Id, $"decision={input.Decision}", input.Reason);
        await Workflow.SaveAsync(c, "CoverageDecision");
        return await DetailAsync(c, actor);
    }

    /// <summary>Refers the case to an insurer (explicit, the citizen's coverage insurer, or by the allocation strategy) via the outbox.</summary>
    [Authorize(MaakomPermissions.Cases.Refer)]
    public async Task<CaseDetailDto> ReferToInsurerAsync(Guid id, ReferInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Cases.Refer);
        EnsureOperations(actor);
        InsuranceCompany? insurer = null;
        if (input.InsuranceCompanyId.HasValue) insurer = await _insurers.GetAsync(input.InsuranceCompanyId.Value);
        else if (c.CitizenCoverageId.HasValue && await _coverages.FindAsync(c.CitizenCoverageId.Value) is { InsuranceCompanyId: not null } cov)
            insurer = await _insurers.GetAsync(cov.InsuranceCompanyId!.Value);
        else if (c.CitizenId.HasValue) insurer = await _coverage.AllocateInsurerAsync(c.CitizenId.Value);
        if (insurer is null || !insurer.IsActive) throw new BusinessException(MaakomErrorCodes.InsurerNotAssigned);

        var change = c.Refer(insurer.Id, Clock.Now);
        await Workflow.RecordTransitionAsync(c, change, input.Note, actor);
        await Workflow.EnsureInProgressAsync(c, actor);
        await _sla.MeetAsync(c, SlaAction.InsuranceReferral, Clock.Now);
        await _sla.StartAsync(c, SlaAction.InsuranceAcknowledgement, Clock.Now);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.ReferredToInsurer, CaseVisibility.Citizen, actor, insurer.NameEn, insurer.NameAr);

        var cov2 = c.CitizenCoverageId.HasValue ? await _coverages.FindAsync(c.CitizenCoverageId.Value) : null;
        await _outbox.EnqueueAsync(OutboxEventTypes.InsuranceReferral, new InsuranceReferralRequest(insurer.Code, c.Id, c.ReferenceNumber,
            cov2?.CertificateNumber, c.PatientDisplayName, c.CountryCode, c.City, c.Category.ToString(), c.Priority.ToString(),
            Truncate(c.Description, 500) ?? ""), c.Id);

        await _notifications.NotifyRoleAsync(NotificationTemplates.InsuranceReferral, MaakomRoles.InsuranceOfficer, insurer.OrganizationId,
            new Dictionary<string, string?> { ["caseReference"] = c.ReferenceNumber, ["country"] = c.CountryCode, ["priority"] = c.Priority.ToString() }, c.Id, c.ReferenceNumber);
        await _notifications.NotifyRoleAsync(NotificationTemplates.InsuranceReferral, MaakomRoles.InsuranceSupervisor, insurer.OrganizationId,
            new Dictionary<string, string?> { ["caseReference"] = c.ReferenceNumber, ["country"] = c.CountryCode, ["priority"] = c.Priority.ToString() }, c.Id, c.ReferenceNumber);
        await NotifyCitizenStatusAsync(c, NotificationTemplates.CaseStatusUpdate, new() { ["statusEn"] = "referred to your insurer", ["statusAr"] = "أحيلت إلى شركة التأمين" });
        await Audit.LogAsync(actor, "Case.ReferredToInsurer", nameof(EmergencyCase), c.Id, c.Id, $"insurer={insurer.Code}", input.Note);
        await Workflow.SaveAsync(c, "Referred");
        return await DetailAsync(c, actor);
    }

    [Authorize(MaakomPermissions.Cases.NotifyEmbassy)]
    public async Task<CaseDetailDto> NotifyEmbassyAsync(Guid id)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Cases.NotifyEmbassy);
        EnsureOperations(actor);
        var embassy = (await _embassies.GetListAsync(e => e.CountryCode == c.CountryCode)).OrderBy(e => e.IsConsulate).FirstOrDefault();
        Guid? orgId = embassy?.OrganizationId;
        if (orgId is null)
        {
            var jurisdictionQuery = await LazyServiceProvider.LazyGetRequiredService<IRepository<Jurisdiction, Guid>>().GetListAsync(j => j.CountryCode == c.CountryCode);
            orgId = jurisdictionQuery.FirstOrDefault()?.OrganizationId;
        }
        Require(orgId.HasValue, "No embassy is registered for this country.");
        c.SetEmbassy(orgId);
        var org = await _organizations.GetAsync(orgId!.Value);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.EmbassyNotified, CaseVisibility.Citizen, actor, org.NameEn, org.NameAr);
        await _notifications.NotifyOrganizationAsync(NotificationTemplates.EmbassyCaseInJurisdiction, orgId.Value,
            new Dictionary<string, string?> { ["caseReference"] = c.ReferenceNumber, ["country"] = c.CountryCode, ["priority"] = c.Priority.ToString() }, c.Id, c.ReferenceNumber);
        await Audit.LogAsync(actor, "Case.EmbassyNotified", nameof(EmergencyCase), c.Id, c.Id, $"embassy={org.Code}");
        await Workflow.SaveAsync(c, "EmbassyNotified");
        return await DetailAsync(c, actor);
    }

    /// <summary>Links an unidentified patient to a citizen record once identity is verified.</summary>
    [Authorize(MaakomPermissions.Cases.IdentifyPatient)]
    public async Task<CaseDetailDto> IdentifyPatientAsync(Guid id, IdentifyPatientInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Cases.IdentifyPatient);
        EnsureOperations(actor);
        var citizen = await _citizens.FirstOrDefaultAsync(x => x.NationalId == input.NationalId);
        Require(citizen is not null, "No programme beneficiary matches this national identifier.");
        c.IdentifyPatient(citizen!.Id, citizen.FullNameEn, Clock.Now);
        var coverage = (await _coverages.GetListAsync(x => x.CitizenId == citizen.Id)).Where(x => x.IsEffectiveAt(c.ReportedAt)).OrderByDescending(x => x.ValidFrom).FirstOrDefault();
        c.LinkCoverage(coverage?.Id);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.IdentityVerified, CaseVisibility.Partner, actor, citizen.FullNameEn, citizen.FullNameAr);
        await NotifyCitizenStatusAsync(c, NotificationTemplates.EmergencyReceived, new() { ["country"] = c.CountryCode, ["priority"] = c.Priority.ToString() });
        await Audit.LogAsync(actor, "Case.PatientIdentified", nameof(EmergencyCase), c.Id, c.Id, $"nationalId={Masking.MaskNationalId(input.NationalId)}");
        await Workflow.SaveAsync(c, "PatientIdentified");
        return await DetailAsync(c, actor);
    }

    [Authorize(MaakomPermissions.Treatment.PublishUpdate)]
    public async Task<CaseDetailDto> PublishUpdateAsync(Guid id, OperationalUpdateInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Treatment.PublishUpdate);
        if (actor.IsCitizen || actor.IsEmbassy) Forbid();
        if (input.Visibility == CaseVisibility.Internal && !actor.SeesAllCases) Forbid();
        c.EnsureActive();
        await Workflow.EnsureInProgressAsync(c, actor);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.OperationalUpdate, input.Visibility, actor, input.TextEn, input.TextAr ?? input.TextEn);
        if (input.Visibility == CaseVisibility.Citizen)
            await NotifyCitizenStatusAsync(c, NotificationTemplates.CaseStatusUpdate, new() { ["statusEn"] = "updated", ["statusAr"] = "تم التحديث" });
        await Audit.LogAsync(actor, "Case.UpdatePublished", nameof(EmergencyCase), c.Id, c.Id, $"visibility={input.Visibility}");
        await Workflow.SaveAsync(c, "UpdatePublished", input.Visibility);
        return await DetailAsync(c, actor);
    }

    [Authorize(MaakomPermissions.Cases.Resolve)]
    public async Task<CaseDetailDto> ResolveAsync(Guid id, ResolveInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Cases.Resolve);
        EnsureOperations(actor);
        c.SetResolution(input.Summary);
        await Workflow.ChangeCaseStatusAsync(c, EmergencyCaseStatus.Resolved, input.Summary, actor);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.Resolved, CaseVisibility.Citizen, actor, input.Summary, input.Summary);
        await NotifyCitizenStatusAsync(c, NotificationTemplates.CaseResolved);
        await Audit.LogAsync(actor, "Case.Resolved", nameof(EmergencyCase), c.Id, c.Id, null, input.Summary);
        await Workflow.SaveAsync(c, "Resolved");
        return await DetailAsync(c, actor);
    }

    [Authorize(MaakomPermissions.Cases.Close)]
    public async Task<CaseDetailDto> CloseAsync(Guid id, OptionalReasonInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Cases.Close);
        EnsureOperations(actor);
        if (CaseStateMachines.IsEvacuationActive(c.EvacuationStatus))
        {
            throw new BusinessException(MaakomErrorCodes.EvacuationPrerequisitesMissing).WithData("missing", "the medical evacuation must be completed or cancelled before closing the case");
        }
        await Workflow.ChangeCaseStatusAsync(c, EmergencyCaseStatus.Closed, input.Reason, actor);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.Closed, CaseVisibility.Citizen, actor, input.Reason);
        await NotifyCitizenStatusAsync(c, NotificationTemplates.CaseStatusUpdate, new() { ["statusEn"] = "closed", ["statusAr"] = "مغلقة" });
        await Audit.LogAsync(actor, "Case.Closed", nameof(EmergencyCase), c.Id, c.Id, null, input.Reason);
        await Workflow.SaveAsync(c, "Closed");
        return await DetailAsync(c, actor);
    }

    /// <summary>Reopens a resolved case, or a closed case within the reopen window. A reason is mandatory and audited.</summary>
    [Authorize(MaakomPermissions.Cases.Reopen)]
    public async Task<CaseDetailDto> ReopenAsync(Guid id, ReasonInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Cases.Reopen);
        EnsureOperations(actor);
        if (!c.CanBeReopened(Clock.Now, Options.ReopenWindowDays))
        {
            throw new BusinessException(MaakomErrorCodes.InvalidTransition).WithData("machine", "Case").WithData("from", c.Status.ToString()).WithData("to", "Reopened (outside reopen window)");
        }
        await Workflow.ChangeCaseStatusAsync(c, EmergencyCaseStatus.InProgress, input.Reason, actor);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.Reopened, CaseVisibility.Citizen, actor, input.Reason);
        await Audit.LogAsync(actor, "Case.Reopened", nameof(EmergencyCase), c.Id, c.Id, null, input.Reason);
        await Workflow.SaveAsync(c, "Reopened");
        return await DetailAsync(c, actor);
    }

    /// <summary>
    /// Cancels a request. The citizen who owns the case may cancel an accidental request before work starts;
    /// operations may cancel with a reason (e.g. confirmed duplicate).
    /// </summary>
    [Authorize(MaakomPermissions.Cases.Default)]
    public async Task<CaseDetailDto> CancelAsync(Guid id, ReasonInput input)
    {
        var (c, actor) = await GetVisibleCaseAsync(id);
        if (AccessPolicy.IsCaseOwner(c, actor))
        {
            if (c.Status is not (EmergencyCaseStatus.New or EmergencyCaseStatus.Acknowledged))
            {
                Forbid("The case is already being handled; please message the operations centre to stop assistance.");
            }
        }
        else
        {
            await AuthorizationService.CheckAsync(MaakomPermissions.Cases.Cancel);
            EnsureOperations(actor);
        }
        c.SetCancellationReason(input.Reason);
        await Workflow.ChangeCaseStatusAsync(c, EmergencyCaseStatus.Cancelled, input.Reason, actor);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.Cancelled, CaseVisibility.Citizen, actor, input.Reason, input.Reason);
        if (AccessPolicy.IsCaseOwner(c, actor) && c.AssignedOfficerId.HasValue)
        {
            await _notifications.NotifyUsersAsync(NotificationTemplates.CaseStatusUpdate, [c.AssignedOfficerId.Value],
                new Dictionary<string, string?> { ["caseReference"] = c.ReferenceNumber, ["statusEn"] = "cancelled by the citizen", ["statusAr"] = "ألغاها المواطن" }, c.Id, c.ReferenceNumber);
        }
        await Audit.LogAsync(actor, "Case.Cancelled", nameof(EmergencyCase), c.Id, c.Id, null, input.Reason);
        await Workflow.SaveAsync(c, "Cancelled");
        return await DetailAsync(c, actor);
    }

    private static string? Truncate(string? s, int max) => s is null ? null : s.Length <= max ? s : s[..max];
}
