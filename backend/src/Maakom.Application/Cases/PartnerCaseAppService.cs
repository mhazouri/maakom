using Maakom.Common;
using Maakom.Documents;
using Maakom.Gop;
using Maakom.Hospitals;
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
using Volo.Abp.Application.Dtos;
using Volo.Abp.Content;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;

namespace Maakom.Cases;

/// <summary>
/// Insurance company / international assistance provider actions, hospital coordination and the Guarantee of Payment workflow.
/// Insurers only reach cases referred to them; GOP issuance is restricted to insurers.
/// </summary>
[Authorize]
public class PartnerCaseAppService : MaakomAppService
{
    private readonly CaseViewBuilder _views;
    private readonly IRepository<InsuranceCompany, Guid> _insurers;
    private readonly IRepository<Organization, Guid> _organizations;
    private readonly IRepository<Hospital, Guid> _hospitals;
    private readonly IRepository<HospitalAdmission, Guid> _admissions;
    private readonly IRepository<GuaranteeOfPayment, Guid> _gops;
    private readonly SlaManager _sla;
    private readonly NotificationManager _notifications;
    private readonly OutboxWriter _outbox;
    private readonly ReferenceGenerator _references;
    private readonly GopDocumentService _gopDocuments;

    public PartnerCaseAppService(
        CaseViewBuilder views,
        IRepository<InsuranceCompany, Guid> insurers,
        IRepository<Organization, Guid> organizations,
        IRepository<Hospital, Guid> hospitals,
        IRepository<HospitalAdmission, Guid> admissions,
        IRepository<GuaranteeOfPayment, Guid> gops,
        SlaManager sla,
        NotificationManager notifications,
        OutboxWriter outbox,
        ReferenceGenerator references,
        GopDocumentService gopDocuments)
    {
        _views = views;
        _insurers = insurers;
        _organizations = organizations;
        _hospitals = hospitals;
        _admissions = admissions;
        _gops = gops;
        _sla = sla;
        _notifications = notifications;
        _outbox = outbox;
        _references = references;
        _gopDocuments = gopDocuments;
    }

    private Task<CaseDetailDto> DetailAsync(EmergencyCase c, ActorScope actor) => _views.BuildDetailAsync(c, actor);

    private static void EnsureInsurer(EmergencyCase c, ActorScope actor)
    {
        if (!actor.IsInsurer || c.InsuranceCompanyId != actor.InsuranceCompanyId)
        {
            Forbid("Only the insurer the case is referred to can perform this action.");
        }
    }

    private static void EnsureCoordinator(ActorScope actor)
    {
        if (!(actor.IsNationalOperations || actor.IsInsurer || actor.IsAssistanceProvider))
        {
            Forbid("Only the operations centre, the assigned insurer or the assistance provider can coordinate treatment.");
        }
    }

    private async Task NotifyCitizenAsync(EmergencyCase c, string template, Dictionary<string, string?>? extra = null)
    {
        if (c.CitizenId is null) return;
        var data = new Dictionary<string, string?> { ["caseReference"] = c.ReferenceNumber };
        if (extra is not null) foreach (var kv in extra) data[kv.Key] = kv.Value;
        await _notifications.NotifyCitizenAsync(template, c.CitizenId.Value, data, c.Id, c.ReferenceNumber);
    }

    private async Task NotifyOperationsAsync(EmergencyCase c, string template, Dictionary<string, string?> data)
    {
        data["caseReference"] = c.ReferenceNumber;
        if (c.AssignedOfficerId.HasValue) await _notifications.NotifyUsersAsync(template, [c.AssignedOfficerId.Value], data, c.Id, c.ReferenceNumber);
        else await _notifications.NotifyRoleAsync(template, MaakomRoles.OperationsSupervisor, null, data, c.Id, c.ReferenceNumber);
    }

    // ---- Insurer referral responses ----------------------------------------------------------

    [Authorize(MaakomPermissions.Insurance.Respond)]
    public async Task<CaseDetailDto> AcknowledgeReferralAsync(Guid id, InsurerDecisionInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Insurance.Respond);
        EnsureInsurer(c, actor);
        await ApplyInsurerResponseAsync(c, actor, InsuranceReferralStatus.Acknowledged, input.ExternalReference, input.Note);
        return await DetailAsync(c, actor);
    }

    [Authorize(MaakomPermissions.Insurance.Respond)]
    public async Task<CaseDetailDto> AcceptReferralAsync(Guid id, InsurerDecisionInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Insurance.Respond);
        EnsureInsurer(c, actor);
        await ApplyInsurerResponseAsync(c, actor, InsuranceReferralStatus.Accepted, input.ExternalReference, input.Note);
        return await DetailAsync(c, actor);
    }

    [Authorize(MaakomPermissions.Insurance.Respond)]
    public async Task<CaseDetailDto> RejectReferralAsync(Guid id, InsurerRejectInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Insurance.Respond);
        EnsureInsurer(c, actor);
        await ApplyInsurerResponseAsync(c, actor, InsuranceReferralStatus.Rejected, null, input.Reason);
        return await DetailAsync(c, actor);
    }

    /// <summary>Shared by the insurer portal and the signed insurer webhook (simulated insurer system).</summary>
    [RemoteService(false)]
    public async Task ApplyInsurerResponseAsync(EmergencyCase c, ActorScope actor, InsuranceReferralStatus to, string? externalReference, string? note)
    {
        c.EnsureActive();
        if (to == InsuranceReferralStatus.Accepted && c.ReferralStatus == InsuranceReferralStatus.Referred)
        {
            // Acceptance implies acknowledgement – record both transitions explicitly.
            var ack = c.ChangeReferral(InsuranceReferralStatus.Acknowledged, Clock.Now);
            await Workflow.RecordTransitionAsync(c, ack, "Implicit acknowledgement on acceptance", actor);
        }
        var change = c.ChangeReferral(to, Clock.Now);
        await Workflow.RecordTransitionAsync(c, change, note, actor);
        if (!string.IsNullOrWhiteSpace(externalReference)) c.ExternalInsurerReference = externalReference;
        await _sla.MeetAsync(c, SlaAction.InsuranceAcknowledgement, Clock.Now);

        var (type, statusEn, statusAr) = to switch
        {
            InsuranceReferralStatus.Acknowledged => (TimelineCatalog.InsurerAcknowledged, "acknowledged", "أكدت الاستلام"),
            InsuranceReferralStatus.Accepted => (TimelineCatalog.InsurerAccepted, "accepted", "قبلت الحالة"),
            _ => (TimelineCatalog.InsurerRejected, "declined", "رفضت التغطية")
        };
        await Workflow.AddTimelineAsync(c, type, to == InsuranceReferralStatus.Rejected ? CaseVisibility.Partner : CaseVisibility.Citizen, actor,
            to == InsuranceReferralStatus.Rejected ? note : externalReference is null ? null : $"Insurer reference {externalReference}");
        if (to == InsuranceReferralStatus.Rejected && c.CoverageStatus is CoverageVerificationStatus.Pending or CoverageVerificationStatus.Eligible or CoverageVerificationStatus.UnderReview)
        {
            var target = c.CoverageStatus == CoverageVerificationStatus.Eligible ? CoverageVerificationStatus.UnderReview : CoverageVerificationStatus.Ineligible;
            if (CaseStateMachines.Coverage.CanTransition(c.CoverageStatus, target))
            {
                var cov = c.ChangeCoverageStatus(target, $"Insurer declined: {note}");
                await Workflow.RecordTransitionAsync(c, cov, note, actor);
            }
        }

        await NotifyOperationsAsync(c, NotificationTemplates.InsuranceResponse, new() { ["statusEn"] = statusEn, ["statusAr"] = statusAr, ["reason"] = note });
        if (to != InsuranceReferralStatus.Rejected)
            await NotifyCitizenAsync(c, NotificationTemplates.CaseStatusUpdate, new() { ["statusEn"] = $"insurer {statusEn}", ["statusAr"] = $"شركة التأمين {statusAr}" });
        await Audit.LogAsync(actor, $"Referral.{to}", nameof(EmergencyCase), c.Id, c.Id, externalReference is null ? null : $"externalRef={externalReference}", note);
        await Workflow.SaveAsync(c, "Referral" + to);
    }

    [Authorize(MaakomPermissions.Insurance.Respond)]
    public async Task<CaseDetailDto> RequestInformationAsync(Guid id, RequestInformationInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Insurance.Respond);
        EnsureInsurer(c, actor);
        c.EnsureActive();
        await Workflow.AddTimelineAsync(c, TimelineCatalog.InsurerInfoRequested, CaseVisibility.Partner, actor, input.Information);
        await NotifyOperationsAsync(c, NotificationTemplates.InsuranceResponse, new() { ["statusEn"] = "requested additional information", ["statusAr"] = "طلبت معلومات إضافية", ["reason"] = input.Information });
        await Audit.LogAsync(actor, "Referral.InformationRequested", nameof(EmergencyCase), c.Id, c.Id, null, input.Information);
        await Workflow.SaveAsync(c, "InformationRequested", CaseVisibility.Partner);
        return await DetailAsync(c, actor);
    }

    [Authorize(MaakomPermissions.Insurance.AssignAssistance)]
    public async Task<CaseDetailDto> AssignAssistanceProviderAsync(Guid id, AssignAssistanceInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Insurance.AssignAssistance);
        EnsureInsurer(c, actor);
        c.EnsureActive();
        var org = await _organizations.GetAsync(input.AssistanceOrganizationId);
        Require(org.Type == OrganizationType.AssistanceProvider && org.IsActive, "The selected organisation is not an active international assistance provider.");
        c.SetAssistanceProvider(org.Id, input.ExternalReference);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.AssistanceProviderAssigned, CaseVisibility.Citizen, actor, org.NameEn, org.NameAr);
        await _outbox.EnqueueAsync(OutboxEventTypes.AssistanceAssigned, new AssistanceAssignmentRequest(org.Code, c.Id, c.ReferenceNumber, c.CountryCode, c.Category.ToString()), c.Id);
        await _notifications.NotifyOrganizationAsync(NotificationTemplates.InsuranceReferral, org.Id,
            new Dictionary<string, string?> { ["caseReference"] = c.ReferenceNumber, ["country"] = c.CountryCode, ["priority"] = c.Priority.ToString() }, c.Id, c.ReferenceNumber);
        await Audit.LogAsync(actor, "Case.AssistanceAssigned", nameof(EmergencyCase), c.Id, c.Id, $"provider={org.Code}");
        await Workflow.SaveAsync(c, "AssistanceAssigned");
        return await DetailAsync(c, actor);
    }

    [Authorize(MaakomPermissions.Insurance.Respond)]
    public async Task<CaseDetailDto> SetExternalReferenceAsync(Guid id, InsurerDecisionInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Insurance.Respond);
        EnsureInsurer(c, actor);
        c.ExternalInsurerReference = input.ExternalReference;
        await Audit.LogAsync(actor, "Case.ExternalReferenceSet", nameof(EmergencyCase), c.Id, c.Id, $"externalRef={input.ExternalReference}");
        await Workflow.SaveAsync(c, "ExternalReference", CaseVisibility.Partner);
        return await DetailAsync(c, actor);
    }

    // ---- Hospital & treatment ----------------------------------------------------------------

    [Authorize(MaakomPermissions.Treatment.Manage)]
    public async Task<CaseDetailDto> SelectHospitalAsync(Guid id, SelectHospitalInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Treatment.Manage);
        EnsureCoordinator(actor);
        c.EnsureActive();
        var hospital = await _hospitals.GetAsync(input.HospitalId);
        c.SetHospital(hospital.Id);
        if (c.TreatmentStatus != TreatmentStatus.Admitted && c.TreatmentStatus != TreatmentStatus.UnderTreatment)
        {
            var change = c.ChangeTreatmentStatus(TreatmentStatus.HospitalIdentified);
            await Workflow.RecordTransitionAsync(c, change, input.Notes, actor);
        }
        foreach (var open in await _admissions.GetListAsync(a => a.CaseId == c.Id && (a.Status == HospitalAdmissionStatus.Requested || a.Status == HospitalAdmissionStatus.Proposed)))
        {
            open.Status = HospitalAdmissionStatus.Cancelled;
            await _admissions.UpdateAsync(open);
        }
        var admission = new HospitalAdmission(GuidGenerator.Create(), c.Id, hospital.Id, Clock.Now) { Notes = input.Notes };
        await _admissions.InsertAsync(admission);
        if (input.SendAdmissionRequest)
        {
            await _outbox.EnqueueAsync(OutboxEventTypes.HospitalAdmissionRequested,
                new HospitalAdmissionRequest(hospital.Code, c.Id, c.ReferenceNumber, c.PatientDisplayName, c.Category.ToString(), c.Priority.ToString()), c.Id);
        }
        await Workflow.EnsureInProgressAsync(c, actor);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.HospitalIdentified, CaseVisibility.Citizen, actor, $"{hospital.NameEn}, {hospital.City}", $"{hospital.NameAr}، {hospital.City}");
        await Audit.LogAsync(actor, "Treatment.HospitalSelected", nameof(EmergencyCase), c.Id, c.Id, $"hospital={hospital.Code}");
        await Workflow.SaveAsync(c, "HospitalSelected");
        return await DetailAsync(c, actor);
    }

    [Authorize(MaakomPermissions.Treatment.Manage)]
    public async Task<CaseDetailDto> RecordHospitalAcceptanceAsync(Guid id, HospitalResponseInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Treatment.Manage);
        EnsureCoordinator(actor);
        await ApplyHospitalResponseAsync(c, actor, accepted: true, input.Ward, input.AttendingPhysician, input.ExternalReference, input.Notes);
        return await DetailAsync(c, actor);
    }

    [Authorize(MaakomPermissions.Treatment.Manage)]
    public async Task<CaseDetailDto> RecordHospitalDeclineAsync(Guid id, ReasonInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Treatment.Manage);
        EnsureCoordinator(actor);
        await ApplyHospitalResponseAsync(c, actor, accepted: false, null, null, null, input.Reason);
        return await DetailAsync(c, actor);
    }

    /// <summary>Shared by the portal and the signed hospital-system webhook.</summary>
    [RemoteService(false)]
    public async Task ApplyHospitalResponseAsync(EmergencyCase c, ActorScope actor, bool accepted, string? ward, string? physician, string? externalRef, string? notes)
    {
        c.EnsureActive();
        if (c.HospitalId is null) throw new BusinessException(MaakomErrorCodes.HospitalRequired);
        var admission = (await _admissions.GetListAsync(a => a.CaseId == c.Id && a.HospitalId == c.HospitalId)).OrderByDescending(a => a.CreationTime).FirstOrDefault()
                        ?? new HospitalAdmission(GuidGenerator.Create(), c.Id, c.HospitalId.Value, Clock.Now);
        var isNew = admission.CreationTime == default;
        admission.Status = accepted ? HospitalAdmissionStatus.Accepted : HospitalAdmissionStatus.Declined;
        admission.RespondedAt = Clock.Now;
        admission.Ward = ward ?? admission.Ward;
        admission.AttendingPhysician = physician ?? admission.AttendingPhysician;
        admission.ExternalReference = externalRef ?? admission.ExternalReference;
        if (!accepted) admission.DeclineReason = notes;
        if (isNew) await _admissions.InsertAsync(admission); else await _admissions.UpdateAsync(admission);

        var hospital = await _hospitals.GetAsync(c.HospitalId.Value);
        if (accepted)
        {
            if (c.TreatmentStatus == TreatmentStatus.Pending)
            {
                await Workflow.RecordTransitionAsync(c, c.ChangeTreatmentStatus(TreatmentStatus.HospitalIdentified), "Hospital identified", actor);
            }
            if (c.TreatmentStatus == TreatmentStatus.HospitalIdentified)
            {
                await Workflow.RecordTransitionAsync(c, c.ChangeTreatmentStatus(TreatmentStatus.Accepted), notes, actor);
            }
            await Workflow.AddTimelineAsync(c, TimelineCatalog.HospitalAccepted, CaseVisibility.Citizen, actor, hospital.NameEn, hospital.NameAr);
            await NotifyCitizenAsync(c, NotificationTemplates.HospitalAccepted, new() { ["hospital"] = hospital.NameEn, ["hospitalAr"] = hospital.NameAr });
        }
        else
        {
            if (c.TreatmentStatus is TreatmentStatus.HospitalIdentified or TreatmentStatus.Accepted)
            {
                await Workflow.RecordTransitionAsync(c, c.ChangeTreatmentStatus(TreatmentStatus.Pending), notes, actor);
            }
            c.SetHospital(null);
            await Workflow.AddTimelineAsync(c, TimelineCatalog.HospitalDeclined, CaseVisibility.Partner, actor, $"{hospital.NameEn}: {notes}");
            await NotifyOperationsAsync(c, NotificationTemplates.InsuranceResponse, new() { ["statusEn"] = $"hospital {hospital.NameEn} declined", ["statusAr"] = "اعتذر المستشفى", ["reason"] = notes });
        }
        await Audit.LogAsync(actor, accepted ? "Treatment.HospitalAccepted" : "Treatment.HospitalDeclined", nameof(EmergencyCase), c.Id, c.Id, $"hospital={hospital.Code}", notes);
        await Workflow.SaveAsync(c, accepted ? "HospitalAccepted" : "HospitalDeclined");
    }

    [Authorize(MaakomPermissions.Treatment.Manage)]
    public async Task<CaseDetailDto> UpdateTreatmentStatusAsync(Guid id, TreatmentStatusInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Treatment.Manage);
        EnsureCoordinator(actor);
        await ApplyTreatmentStatusAsync(c, actor, input.Status, input.Note);
        return await DetailAsync(c, actor);
    }

    [RemoteService(false)]
    public async Task ApplyTreatmentStatusAsync(EmergencyCase c, ActorScope actor, TreatmentStatus status, string? note)
    {
        c.EnsureActive();
        if (status is TreatmentStatus.Admitted or TreatmentStatus.UnderTreatment && c.HospitalId is null) throw new BusinessException(MaakomErrorCodes.HospitalRequired);
        var change = c.ChangeTreatmentStatus(status);
        await Workflow.RecordTransitionAsync(c, change, note, actor);
        var admission = c.HospitalId.HasValue
            ? (await _admissions.GetListAsync(a => a.CaseId == c.Id && a.HospitalId == c.HospitalId)).OrderByDescending(a => a.CreationTime).FirstOrDefault()
            : null;
        if (admission is not null)
        {
            if (status == TreatmentStatus.Admitted) { admission.Status = HospitalAdmissionStatus.Admitted; admission.AdmittedAt = Clock.Now; }
            if (status == TreatmentStatus.Discharged) { admission.Status = HospitalAdmissionStatus.Discharged; admission.DischargedAt = Clock.Now; }
            await _admissions.UpdateAsync(admission);
        }
        var type = status switch
        {
            TreatmentStatus.Admitted => TimelineCatalog.PatientAdmitted,
            TreatmentStatus.UnderTreatment => TimelineCatalog.TreatmentStarted,
            TreatmentStatus.Discharged => TimelineCatalog.PatientDischarged,
            TreatmentStatus.Accepted => TimelineCatalog.HospitalAccepted,
            _ => TimelineCatalog.OperationalUpdate
        };
        await Workflow.AddTimelineAsync(c, type, CaseVisibility.Citizen, actor, note, note);
        await NotifyCitizenAsync(c, NotificationTemplates.CaseStatusUpdate, new() { ["statusEn"] = $"treatment: {status}", ["statusAr"] = "تحديث العلاج" });
        await Audit.LogAsync(actor, "Treatment.StatusChanged", nameof(EmergencyCase), c.Id, c.Id, $"status={status}", note);
        await Workflow.SaveAsync(c, "Treatment" + status);
    }

    // ---- Guarantee of payment ----------------------------------------------------------------

    [Authorize(MaakomPermissions.Insurance.GopRequest)]
    public async Task<GopDto> RequestGopAsync(Guid id, RequestGopInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Insurance.GopRequest);
        EnsureCoordinator(actor);
        c.EnsureActive();
        if (c.InsuranceCompanyId is null || c.ReferralStatus == InsuranceReferralStatus.NotReferred) throw new BusinessException(MaakomErrorCodes.InsurerNotAssigned);
        var hospitalId = input.HospitalId ?? c.HospitalId ?? throw new BusinessException(MaakomErrorCodes.HospitalRequired);
        var hospital = await _hospitals.GetAsync(hospitalId);
        var insurer = await _insurers.GetAsync(c.InsuranceCompanyId.Value);

        var gop = new GuaranteeOfPayment(GuidGenerator.Create(), await _references.NextGopReferenceAsync(), c.Id, c.ReferenceNumber, insurer.Id, hospital.Id,
            input.RequestedAmount, input.Currency, input.CoveredServices, actor.UserId, Clock.Now);
        await _gops.InsertAsync(gop);
        await Workflow.RecordTransitionAsync(c, c.ChangeGopStatus(GopStatus.Requested), $"GOP {gop.Reference} requested", actor);
        await Workflow.EnsureInProgressAsync(c, actor);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.GopRequested, CaseVisibility.Citizen, actor, gop.Reference, gop.Reference);
        await _outbox.EnqueueAsync(OutboxEventTypes.GopRequested, new GopRequestMessage(insurer.Code, c.Id, c.ReferenceNumber, gop.Id, gop.Reference,
            hospital.NameEn, input.RequestedAmount, gop.Currency, input.CoveredServices), c.Id);
        await _notifications.NotifyRoleAsync(NotificationTemplates.InsuranceReferral, MaakomRoles.InsuranceOfficer, insurer.OrganizationId,
            new Dictionary<string, string?> { ["caseReference"] = c.ReferenceNumber, ["country"] = c.CountryCode, ["priority"] = $"GOP {gop.Reference}" }, c.Id, c.ReferenceNumber);
        await Audit.LogAsync(actor, "Gop.Requested", nameof(GuaranteeOfPayment), gop.Id, c.Id, $"ref={gop.Reference}; amount={input.RequestedAmount} {gop.Currency}");
        await Workflow.SaveAsync(c, "GopRequested");
        return await _views.MapGopAsync(gop);
    }

    [Authorize(MaakomPermissions.Insurance.GopIssue)]
    public async Task<GopDto> IssueGopAsync(Guid id, IssueGopInput input)
    {
        var gop = await _gops.GetAsync(id);
        var (c, actor) = await GetCaseForActionAsync(gop.CaseId, MaakomPermissions.Insurance.GopIssue);
        EnsureInsurer(c, actor);
        if (gop.InsuranceCompanyId != actor.InsuranceCompanyId) Forbid();
        await ApplyGopIssueAsync(gop, c, actor, input.ApprovedAmount, input.Currency, input.ValidityDays, input.CoveredServices, input.ExternalReference);
        return await _views.MapGopAsync(gop);
    }

    /// <summary>Shared by the insurer portal and the insurer webhook.</summary>
    [RemoteService(false)]
    public async Task ApplyGopIssueAsync(GuaranteeOfPayment gop, EmergencyCase c, ActorScope actor, decimal? amount, string? currency, int validityDays, string? coveredServices, string? externalRef)
    {
        if (gop.Status is GopStatus.Requested or GopStatus.UnderReview)
        {
            var approvedAmount = amount ?? gop.RequestedAmount ?? throw new BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", "An approved amount is required.");
            gop.Approve(approvedAmount, currency ?? gop.Currency, Clock.Now);
            await Workflow.RecordTransitionAsync(c, c.ChangeGopStatus(GopStatus.Approved), $"GOP {gop.Reference} approved", actor);
        }
        if (!string.IsNullOrWhiteSpace(coveredServices)) gop.CoveredServices = coveredServices;
        if (!string.IsNullOrWhiteSpace(externalRef)) gop.ExternalReference = externalRef;
        var from = Clock.Now;
        gop.Issue(from, from.AddDays(Math.Clamp(validityDays, 1, 365)), actor.UserId, actor.Name, Clock.Now);
        await Workflow.RecordTransitionAsync(c, c.ChangeGopStatus(GopStatus.Issued), $"GOP {gop.Reference} issued", actor);

        var insurer = await _insurers.GetAsync(gop.InsuranceCompanyId);
        var hospital = await _hospitals.GetAsync(gop.HospitalId);
        var attachment = await _gopDocuments.GenerateAndStoreAsync(gop, c, insurer, hospital, actor);
        gop.DocumentAttachmentId = attachment.Id;
        await _gops.UpdateAsync(gop);

        await Workflow.AddTimelineAsync(c, TimelineCatalog.GopIssued, CaseVisibility.Citizen, actor,
            $"{gop.Reference} – valid until {gop.ValidUntil:yyyy-MM-dd}", $"{gop.Reference} – صالح حتى {gop.ValidUntil:yyyy-MM-dd}");
        await _outbox.EnqueueAsync(OutboxEventTypes.GopIssued, new GopTransmission(hospital.Code, gop.Reference, c.ReferenceNumber, gop.ApprovedAmount!.Value, gop.Currency, gop.ValidUntil!.Value), c.Id);
        await NotifyCitizenAsync(c, NotificationTemplates.GopIssued, new() { ["gopReference"] = gop.Reference, ["hospital"] = hospital.NameEn });
        await NotifyOperationsAsync(c, NotificationTemplates.GopIssued, new() { ["gopReference"] = gop.Reference, ["hospital"] = hospital.NameEn });
        await Audit.LogAsync(actor, "Gop.Issued", nameof(GuaranteeOfPayment), gop.Id, c.Id, $"ref={gop.Reference}; amount={gop.ApprovedAmount} {gop.Currency}");
        await Workflow.SaveAsync(c, "GopIssued");
    }

    [Authorize(MaakomPermissions.Insurance.GopIssue)]
    public async Task<GopDto> MarkGopUnderReviewAsync(Guid id)
    {
        var gop = await _gops.GetAsync(id);
        var (c, actor) = await GetCaseForActionAsync(gop.CaseId, MaakomPermissions.Insurance.GopIssue);
        EnsureInsurer(c, actor);
        gop.MarkUnderReview();
        await _gops.UpdateAsync(gop);
        await Workflow.RecordTransitionAsync(c, c.ChangeGopStatus(GopStatus.UnderReview), $"GOP {gop.Reference} under review", actor);
        await Audit.LogAsync(actor, "Gop.UnderReview", nameof(GuaranteeOfPayment), gop.Id, c.Id);
        await Workflow.SaveAsync(c, "GopUnderReview", CaseVisibility.Partner);
        return await _views.MapGopAsync(gop);
    }

    [Authorize(MaakomPermissions.Insurance.GopIssue)]
    public async Task<GopDto> RejectGopAsync(Guid id, ReasonInput input)
    {
        var gop = await _gops.GetAsync(id);
        var (c, actor) = await GetCaseForActionAsync(gop.CaseId, MaakomPermissions.Insurance.GopIssue);
        EnsureInsurer(c, actor);
        await ApplyGopRejectAsync(gop, c, actor, input.Reason);
        return await _views.MapGopAsync(gop);
    }

    [RemoteService(false)]
    public async Task ApplyGopRejectAsync(GuaranteeOfPayment gop, EmergencyCase c, ActorScope actor, string reason)
    {
        gop.Reject(reason, Clock.Now);
        await _gops.UpdateAsync(gop);
        await Workflow.RecordTransitionAsync(c, c.ChangeGopStatus(GopStatus.Rejected), reason, actor);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.GopRejected, CaseVisibility.Partner, actor, $"{gop.Reference}: {reason}");
        await NotifyOperationsAsync(c, NotificationTemplates.InsuranceResponse, new() { ["statusEn"] = $"declined GOP {gop.Reference}", ["statusAr"] = "رفضت خطاب الضمان", ["reason"] = reason });
        await Audit.LogAsync(actor, "Gop.Rejected", nameof(GuaranteeOfPayment), gop.Id, c.Id, null, reason);
        await Workflow.SaveAsync(c, "GopRejected");
    }

    [Authorize(MaakomPermissions.Insurance.GopIssue)]
    public async Task<GopDto> CancelGopAsync(Guid id, ReasonInput input)
    {
        var gop = await _gops.GetAsync(id);
        var (c, actor) = await GetCaseForActionAsync(gop.CaseId, MaakomPermissions.Insurance.GopIssue);
        EnsureInsurer(c, actor);
        gop.Cancel(input.Reason);
        await _gops.UpdateAsync(gop);
        await Workflow.RecordTransitionAsync(c, c.ChangeGopStatus(GopStatus.Cancelled), input.Reason, actor);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.GopCancelled, CaseVisibility.Partner, actor, $"{gop.Reference}: {input.Reason}");
        await Audit.LogAsync(actor, "Gop.Cancelled", nameof(GuaranteeOfPayment), gop.Id, c.Id, null, input.Reason);
        await Workflow.SaveAsync(c, "GopCancelled");
        return await _views.MapGopAsync(gop);
    }

    /// <summary>GOP register: insurers see their own GOPs, operations/oversight see all. Embassies have no access.</summary>
    [Authorize(MaakomPermissions.Cases.Default)]
    public async Task<PagedResultDto<GopDto>> GetGopsAsync(PagedResultRequestDto input, GopStatus? status = null)
    {
        var actor = await GetActorAsync();
        if (!(actor.SeesAllCases || actor.IsInsurer)) Forbid();
        var q = await _gops.GetQueryableAsync();
        if (actor.IsInsurer) q = q.Where(g => g.InsuranceCompanyId == actor.InsuranceCompanyId);
        if (status.HasValue) q = q.Where(g => g.Status == status);
        var total = await AsyncExecuter.CountAsync(q);
        var list = await AsyncExecuter.ToListAsync(q.OrderByDescending(g => g.RequestedAt).Skip(input.SkipCount).Take(input.MaxResultCount));
        var insurers = (await _insurers.GetListAsync()).ToDictionary(i => i.Id);
        var items = new List<GopDto>();
        foreach (var g in list) items.Add(await _views.MapGopAsync(g, insurers));
        return new PagedResultDto<GopDto>(total, items);
    }

    /// <summary>Downloads the demonstration GOP PDF (watermarked "DEMO – NOT A VALID FINANCIAL GUARANTEE").</summary>
    [Authorize(MaakomPermissions.Cases.Default)]
    public async Task<IRemoteStreamContent> GetGopPdfAsync(Guid id)
    {
        var gop = await _gops.GetAsync(id);
        var (c, actor) = await GetVisibleCaseAsync(gop.CaseId);
        if (actor.IsEmbassy) Forbid("Financial guarantees are not available to embassy officers.");
        if (actor.IsInsurer && gop.InsuranceCompanyId != actor.InsuranceCompanyId) throw new EntityNotFoundException(typeof(GuaranteeOfPayment), id);
        var insurer = await _insurers.GetAsync(gop.InsuranceCompanyId);
        var hospital = await _hospitals.GetAsync(gop.HospitalId);
        var bytes = _gopDocuments.Render(gop, c, insurer, hospital);
        await Audit.LogAsync(actor, "Gop.Downloaded", nameof(GuaranteeOfPayment), gop.Id, c.Id);
        return new RemoteStreamContent(new MemoryStream(bytes), $"{gop.Reference}-DEMO.pdf", "application/pdf");
    }
}
