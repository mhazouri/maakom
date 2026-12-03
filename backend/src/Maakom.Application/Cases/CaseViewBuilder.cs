using Maakom.Citizens;
using Maakom.Common;
using Maakom.Documents;
using Maakom.Embassies;
using Maakom.Evacuation;
using Maakom.Exceptional;
using Maakom.Gop;
using Maakom.Hospitals;
using Maakom.Insurance;
using Maakom.Organizations;
using Maakom.Permissions;
using Maakom.Reference;
using Maakom.Security;
using Maakom.Sla;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Timing;

namespace Maakom.Cases;

/// <summary>Builds visibility-aware case DTOs (summary lists and the full case workspace).</summary>
public class CaseViewBuilder : ITransientDependency
{
    private readonly IRepository<Country, string> _countries;
    private readonly IRepository<InsuranceCompany, Guid> _insurers;
    private readonly IRepository<Hospital, Guid> _hospitals;
    private readonly IRepository<HospitalAdmission, Guid> _admissions;
    private readonly IRepository<SlaInstance, Guid> _sla;
    private readonly IRepository<SlaPolicy, Guid> _slaPolicies;
    private readonly IRepository<Escalation, Guid> _escalations;
    private readonly IRepository<Citizen, Guid> _citizens;
    private readonly IRepository<EmergencyContact, Guid> _contacts;
    private readonly IRepository<CitizenCoverage, Guid> _coverages;
    private readonly IRepository<InsurancePolicy, Guid> _policies;
    private readonly IRepository<GuaranteeOfPayment, Guid> _gops;
    private readonly IRepository<MedicalEvacuation, Guid> _evacuations;
    private readonly IRepository<MedicalClearance, Guid> _clearances;
    private readonly IRepository<TransportProvider, Guid> _providers;
    private readonly IRepository<Organization, Guid> _organizations;
    private readonly IRepository<ExceptionalCoverageRequest, Guid> _exceptional;
    private readonly IRepository<CaseAssignment, Guid> _assignments;
    private readonly IRepository<ConsularAssistanceRecord, Guid> _consular;
    private readonly IRepository<Attachment, Guid> _attachments;
    private readonly CaseAccessPolicy _policy;
    private readonly IPermissionChecker _permissions;
    private readonly IClock _clock;

    public CaseViewBuilder(
        IRepository<Country, string> countries,
        IRepository<InsuranceCompany, Guid> insurers,
        IRepository<Hospital, Guid> hospitals,
        IRepository<HospitalAdmission, Guid> admissions,
        IRepository<SlaInstance, Guid> sla,
        IRepository<SlaPolicy, Guid> slaPolicies,
        IRepository<Escalation, Guid> escalations,
        IRepository<Citizen, Guid> citizens,
        IRepository<EmergencyContact, Guid> contacts,
        IRepository<CitizenCoverage, Guid> coverages,
        IRepository<InsurancePolicy, Guid> policies,
        IRepository<GuaranteeOfPayment, Guid> gops,
        IRepository<MedicalEvacuation, Guid> evacuations,
        IRepository<MedicalClearance, Guid> clearances,
        IRepository<TransportProvider, Guid> providers,
        IRepository<Organization, Guid> organizations,
        IRepository<ExceptionalCoverageRequest, Guid> exceptional,
        IRepository<CaseAssignment, Guid> assignments,
        IRepository<ConsularAssistanceRecord, Guid> consular,
        IRepository<Attachment, Guid> attachments,
        CaseAccessPolicy policy,
        IPermissionChecker permissions,
        IClock clock)
    {
        _countries = countries;
        _insurers = insurers;
        _hospitals = hospitals;
        _admissions = admissions;
        _sla = sla;
        _slaPolicies = slaPolicies;
        _escalations = escalations;
        _citizens = citizens;
        _contacts = contacts;
        _coverages = coverages;
        _policies = policies;
        _gops = gops;
        _evacuations = evacuations;
        _clearances = clearances;
        _providers = providers;
        _organizations = organizations;
        _exceptional = exceptional;
        _assignments = assignments;
        _consular = consular;
        _attachments = attachments;
        _policy = policy;
        _permissions = permissions;
        _clock = clock;
    }

    public async Task<List<CaseSummaryDto>> BuildSummariesAsync(IReadOnlyCollection<EmergencyCase> cases)
    {
        if (cases.Count == 0) return new List<CaseSummaryDto>();
        var ids = cases.Select(c => c.Id).ToList();
        var countries = (await _countries.GetListAsync()).ToDictionary(c => c.Id);
        var insurers = (await _insurers.GetListAsync()).ToDictionary(i => i.Id);
        var hospitalIds = cases.Where(c => c.HospitalId.HasValue).Select(c => c.HospitalId!.Value).Distinct().ToList();
        var hospitals = hospitalIds.Count == 0 ? new Dictionary<Guid, Hospital>() : (await _hospitals.GetListAsync(h => hospitalIds.Contains(h.Id))).ToDictionary(h => h.Id);
        var sla = await _sla.GetListAsync(s => ids.Contains(s.CaseId) && (s.Status == SlaInstanceStatus.Breached || s.Status == SlaInstanceStatus.Warning));
        var escalations = await _escalations.GetListAsync(e => ids.Contains(e.CaseId) && e.Status != EscalationStatus.Resolved);

        return cases.Select(c =>
        {
            var dto = new CaseSummaryDto();
            Fill(dto, c, countries, insurers, hospitals);
            dto.HasSlaBreach = sla.Any(s => s.CaseId == c.Id && s.Status == SlaInstanceStatus.Breached);
            dto.HasSlaWarning = sla.Any(s => s.CaseId == c.Id && s.Status == SlaInstanceStatus.Warning);
            dto.OpenEscalations = escalations.Count(e => e.CaseId == c.Id);
            return dto;
        }).ToList();
    }

    public async Task<CaseDetailDto> BuildDetailAsync(EmergencyCase c, ActorScope actor)
    {
        var countries = (await _countries.GetListAsync()).ToDictionary(x => x.Id);
        var insurers = (await _insurers.GetListAsync()).ToDictionary(i => i.Id);
        var hospitals = new Dictionary<Guid, Hospital>();
        if (c.HospitalId.HasValue && await _hospitals.FindAsync(c.HospitalId.Value) is { } h) hospitals[h.Id] = h;

        var dto = new CaseDetailDto();
        Fill(dto, c, countries, insurers, hospitals);
        var internalView = actor.SeesAllCases;
        var partnerView = actor.IsInsurer || actor.IsAssistanceProvider || actor.IsEmbassy;
        dto.ViewLevel = internalView ? "Internal" : partnerView ? "Partner" : "Citizen";
        dto.ConcurrencyStamp = c.ConcurrencyStamp;
        dto.Description = c.Description;
        dto.LocationText = c.LocationText;
        dto.LocationAccuracyMeters = c.LocationAccuracyMeters;
        dto.AlternativePhone = c.AlternativePhone;
        dto.ReportedHospitalName = c.ReportedHospitalName;
        dto.UnidentifiedDescription = c.UnidentifiedDescription;
        dto.PatientPassportNumber = internalView || actor.IsEmbassy || _policy.IsCaseOwner(c, actor) ? c.PatientPassportNumber : null;
        dto.CoverageDecisionReason = c.CoverageDecisionReason;
        dto.ExternalInsurerReference = internalView || actor.IsInsurer || actor.IsAssistanceProvider ? c.ExternalInsurerReference : null;
        dto.ExternalAssistanceReference = internalView || actor.IsInsurer || actor.IsAssistanceProvider ? c.ExternalAssistanceReference : null;
        dto.AssistanceProviderId = c.AssistanceProviderId;
        dto.EmbassyOrganizationId = c.EmbassyOrganizationId;
        dto.ResolutionSummary = c.ResolutionSummary;
        dto.CancellationReason = c.CancellationReason;
        dto.FirstCitizenContactAt = c.FirstCitizenContactAt;
        dto.ReferredAt = c.ReferredAt;
        dto.InsurerAcknowledgedAt = c.InsurerAcknowledgedAt;
        dto.ResolvedAt = c.ResolvedAt;
        dto.ClosedAt = c.ClosedAt;
        dto.ReopenCount = c.ReopenCount;
        if (countries.TryGetValue(c.CountryCode, out var country))
        {
            dto.LocalTimeZone = country.TimeZone;
            dto.LocalEmergencyNumber = country.EmergencyNumber;
        }

        if (c.AssistanceProviderId.HasValue)
            dto.AssistanceProviderName = (await _organizations.FindAsync(c.AssistanceProviderId.Value))?.NameEn;
        if (c.EmbassyOrganizationId.HasValue)
            dto.EmbassyName = (await _organizations.FindAsync(c.EmbassyOrganizationId.Value))?.NameEn;

        // Citizen profile: national id is masked except for national operations staff; medical notes only for clinical/ops roles and the patient.
        if (c.CitizenId.HasValue && await _citizens.FindAsync(c.CitizenId.Value) is { } citizen)
        {
            var isOwner = _policy.IsCaseOwner(c, actor);
            var medicalAllowed = actor.IsNationalOperations || isOwner || actor.IsInsurer || actor.IsAssistanceProvider;
            dto.Citizen = new CitizenBriefDto
            {
                Id = citizen.Id,
                FullNameEn = citizen.FullNameEn,
                FullNameAr = citizen.FullNameAr,
                NationalId = actor.IsNationalOperations || isOwner ? citizen.NationalId : Masking.MaskNationalId(citizen.NationalId),
                PhoneNumber = citizen.PhoneNumber,
                Email = internalView || isOwner ? citizen.Email : null,
                DateOfBirth = citizen.DateOfBirth,
                Gender = citizen.Gender.ToString(),
                PassportNumber = internalView || actor.IsEmbassy || isOwner ? citizen.PassportNumber : null,
                BloodType = medicalAllowed ? citizen.BloodType : null,
                MedicalNotes = medicalAllowed ? citizen.MedicalNotes : null,
                PreferredLanguage = citizen.PreferredLanguage,
                EmergencyContacts = internalView || isOwner || actor.IsEmbassy
                    ? (await _contacts.GetListAsync(x => x.CitizenId == citizen.Id)).Select(x => new EmergencyContactDto
                    {
                        Id = x.Id, Name = x.Name, Relationship = x.Relationship, PhoneNumber = x.PhoneNumber, IsPrimary = x.IsPrimary
                    }).ToList()
                    : new()
            };
        }

        if (c.CitizenCoverageId.HasValue && await _coverages.FindAsync(c.CitizenCoverageId.Value) is { } cov)
        {
            var pol = cov.PolicyId == Guid.Empty ? null : await _policies.FindAsync(cov.PolicyId, includeDetails: false);
            var ins = cov.InsuranceCompanyId.HasValue && insurers.TryGetValue(cov.InsuranceCompanyId.Value, out var i) ? i : null;
            dto.Coverage = new CoverageBriefDto
            {
                Id = cov.Id,
                CertificateNumber = cov.CertificateNumber,
                Status = cov.Status,
                PolicyCode = pol?.Code,
                PolicyNameEn = pol?.NameEn,
                PolicyNameAr = pol?.NameAr,
                InsurerNameEn = ins?.NameEn,
                InsurerNameAr = ins?.NameAr,
                ValidFrom = cov.ValidFrom,
                ValidTo = cov.ValidTo,
                DestinationCountryCode = cov.DestinationCountryCode
            };
        }

        if (c.HospitalId.HasValue && hospitals.TryGetValue(c.HospitalId.Value, out var hospital))
        {
            dto.Hospital = MapHospital(hospital);
        }
        var admission = (await _admissions.GetListAsync(a => a.CaseId == c.Id)).OrderByDescending(a => a.CreationTime).FirstOrDefault();
        if (admission is not null)
        {
            var admHospital = FindHospital(admission.HospitalId);
            dto.Admission = new HospitalAdmissionDto
            {
                Id = admission.Id,
                HospitalId = admission.HospitalId,
                HospitalName = (await admHospital)?.NameEn,
                Status = admission.Status,
                RequestedAt = admission.RequestedAt,
                RespondedAt = admission.RespondedAt,
                AdmittedAt = admission.AdmittedAt,
                DischargedAt = admission.DischargedAt,
                Ward = admission.Ward,
                AttendingPhysician = internalView || actor.IsInsurer || actor.IsAssistanceProvider ? admission.AttendingPhysician : null,
                ExternalReference = admission.ExternalReference,
                DeclineReason = admission.DeclineReason
            };
        }

        // GOP details are financial: hidden from embassy officers.
        if (!actor.IsEmbassy)
        {
            var gops = (await _gops.GetListAsync(g => g.CaseId == c.Id)).OrderByDescending(g => g.RequestedAt).ToList();
            foreach (var g in gops)
            {
                dto.Gops.Add(await MapGopAsync(g, insurers));
            }
        }

        var evac = (await _evacuations.GetListAsync(e => e.CaseId == c.Id, includeDetails: true)).OrderByDescending(e => e.RequestedAt).FirstOrDefault();
        if (evac is not null)
        {
            dto.Evacuation = await MapEvacuationAsync(evac, actor);
        }

        if (internalView)
        {
            var policies = (await _slaPolicies.GetListAsync()).ToDictionary(p => p.Id);
            dto.Sla = (await _sla.GetListAsync(s => s.CaseId == c.Id)).OrderBy(s => s.StartedAt).Select(s => MapSla(s, policies)).ToList();
            dto.Escalations = (await _escalations.GetListAsync(e => e.CaseId == c.Id)).OrderByDescending(e => e.RaisedAt).Select(e => MapEscalation(e, c.ReferenceNumber)).ToList();
            dto.Assignments = (await _assignments.GetListAsync(a => a.CaseId == c.Id)).OrderByDescending(a => a.AssignedAt).Select(a => new CaseAssignmentDto
            {
                AssigneeUserId = a.AssigneeUserId, AssigneeName = a.AssigneeName, AssignedByName = a.AssignedByName,
                AssignedAt = a.AssignedAt, EndedAt = a.EndedAt, Reason = a.Reason, IsCurrent = a.IsCurrent
            }).ToList();
            dto.ExceptionalRequests = (await _exceptional.GetListAsync(x => x.CaseId == c.Id)).OrderByDescending(x => x.SubmittedAt)
                .Select(x => MapExceptional(x, c)).ToList();
        }
        else if (actor.IsInsurer)
        {
            dto.Sla = (await _sla.GetListAsync(s => s.CaseId == c.Id && s.Action == SlaAction.InsuranceAcknowledgement))
                .Select(s => MapSla(s, new Dictionary<Guid, SlaPolicy>())).ToList();
        }

        if (internalView || actor.IsEmbassy)
        {
            dto.ConsularAssistance = (await _consular.GetListAsync(x => x.CaseId == c.Id)).OrderByDescending(x => x.PerformedAt)
                .Select(x => new ConsularAssistanceDto { Id = x.Id, AssistanceType = x.AssistanceType, Details = x.Details, PerformedAt = x.PerformedAt, OfficerName = x.OfficerName })
                .ToList();
        }

        dto.AllowedActions = await ComputeAllowedActionsAsync(c, actor, evac);
        return dto;

        async Task<Hospital?> FindHospital(Guid id) => hospitals.TryGetValue(id, out var hh) ? hh : await _hospitals.FindAsync(id);
    }

    public async Task<List<string>> ComputeAllowedActionsAsync(EmergencyCase c, ActorScope actor, MedicalEvacuation? evac)
    {
        var actions = new List<string>();
        async Task<bool> Has(string p) => await _permissions.IsGrantedAsync(p);
        var active = c.IsActive;

        if (_policy.IsCaseOwner(c, actor))
        {
            if (c.Status is EmergencyCaseStatus.New or EmergencyCaseStatus.Acknowledged) actions.Add("cancel");
            if (active)
            {
                actions.AddRange(["message", "uploadDocument", "updateLocation"]);
            }
            return actions;
        }
        if (actor.IsCitizen) return actions; // family followers are read-only

        if (actor.IsNationalOperations)
        {
            if (c.Status == EmergencyCaseStatus.New && await Has(MaakomPermissions.Cases.Acknowledge)) actions.Add("acknowledge");
            if (active && await Has(MaakomPermissions.Cases.Assign)) actions.Add("assign");
            if (active && await Has(MaakomPermissions.Cases.Escalate)) actions.Add("escalate");
            if (active && await Has(MaakomPermissions.Cases.Update))
                actions.AddRange(["update", "changePriority", "contactCitizen", "requestDocuments", "updateLocation"]);
            if (await Has(MaakomPermissions.Cases.ViewInternal)) actions.Add("addNote");
            if (active && await Has(MaakomPermissions.Cases.VerifyCoverage)) actions.AddRange(["verifyCoverage", "setCoverageDecision"]);
            if (active && c.ReferralStatus is InsuranceReferralStatus.NotReferred or InsuranceReferralStatus.Rejected && await Has(MaakomPermissions.Cases.Refer)) actions.Add("refer");
            if (active && await Has(MaakomPermissions.Cases.NotifyEmbassy)) actions.Add("notifyEmbassy");
            if (active && c.IsUnidentified && await Has(MaakomPermissions.Cases.IdentifyPatient)) actions.Add("identifyPatient");
            if (active && c.CoverageStatus == CoverageVerificationStatus.Ineligible && await Has(MaakomPermissions.Exceptional.Request))
            {
                var pending = await _exceptional.AnyAsync(x => x.CaseId == c.Id && (x.Status == Exceptional.ExceptionalRequestStatus.Submitted || x.Status == Exceptional.ExceptionalRequestStatus.UnderReview));
                if (!pending) actions.Add("requestExceptional");
            }
            if (c.Status == EmergencyCaseStatus.InProgress && await Has(MaakomPermissions.Cases.Resolve)) actions.Add("resolve");
            if (c.Status == EmergencyCaseStatus.Resolved && await Has(MaakomPermissions.Cases.Close)) actions.Add("close");
            if (c.CanBeReopened(_clock.Now, 30) && await Has(MaakomPermissions.Cases.Reopen)) actions.Add("reopen");
            if (active && await Has(MaakomPermissions.Cases.Cancel)) actions.Add("cancel");
        }

        if (actor.IsInsurer && active)
        {
            if (c.ReferralStatus == InsuranceReferralStatus.Referred) actions.Add("insurerAcknowledge");
            if (c.ReferralStatus is InsuranceReferralStatus.Referred or InsuranceReferralStatus.Acknowledged)
                actions.AddRange(["insurerAccept", "insurerReject", "requestInformation"]);
            if (c.ReferralStatus == InsuranceReferralStatus.Accepted && await Has(MaakomPermissions.Insurance.AssignAssistance)) actions.Add("assignAssistance");
            if (c.GopStatus is GopStatus.Requested or GopStatus.UnderReview or GopStatus.Approved && await Has(MaakomPermissions.Insurance.GopIssue))
                actions.AddRange(["issueGop", "rejectGop"]);
            actions.Add("updateExternalReference");
        }

        var partnerCoordinator = actor.IsNationalOperations || actor.IsInsurer || actor.IsAssistanceProvider;
        if (partnerCoordinator && active)
        {
            if (await Has(MaakomPermissions.Treatment.Manage)) actions.AddRange(["selectHospital", "recordHospitalResponse", "updateTreatment"]);
            if (await Has(MaakomPermissions.Treatment.PublishUpdate)) actions.Add("publishUpdate");
            if (c.HospitalId.HasValue && c.GopStatus is GopStatus.NotRequired or GopStatus.Rejected or GopStatus.Cancelled or GopStatus.Expired or GopStatus.Issued
                && c.ReferralStatus != InsuranceReferralStatus.NotReferred && await Has(MaakomPermissions.Insurance.GopRequest)) actions.Add("requestGop");
            if (c.EvacuationStatus is EvacuationStatus.NotRequired or EvacuationStatus.Cancelled && await Has(MaakomPermissions.Evacuation.Manage)) actions.Add("requestEvacuation");
        }

        if (evac is not null && evac.IsActive)
        {
            if (await Has(MaakomPermissions.Evacuation.Manage) && (actor.IsNationalOperations || actor.IsInsurer || actor.IsAssistanceProvider))
                actions.Add("manageEvacuation");
            if (await Has(MaakomPermissions.Evacuation.MedicalClearance) && evac.Status is EvacuationStatus.Requested or EvacuationStatus.MedicalReview)
                actions.Add("recordClearance");
            if (await Has(MaakomPermissions.Evacuation.FinancialApproval) && evac.FinancialApproval == FinancialApprovalStatus.Pending
                && (actor.IsInsurer || actor.HasRole(MaakomRoles.ExceptionalCoverageApprover)))
                actions.Add("financialApproval");
        }

        if (actor.IsEmbassy && await Has(MaakomPermissions.Embassy.RecordAssistance)) actions.Add("recordAssistance");
        if (active && await Has(MaakomPermissions.Messaging.Send) && !actor.HasRole(MaakomRoles.Auditor)) actions.Add("message");
        if (active && await Has(MaakomPermissions.Documents.Upload)) actions.Add("uploadDocument");
        return actions.Distinct().ToList();
    }

    private static void Fill(CaseSummaryDto dto, EmergencyCase c, IReadOnlyDictionary<string, Country> countries,
        IReadOnlyDictionary<Guid, InsuranceCompany> insurers, IReadOnlyDictionary<Guid, Hospital> hospitals)
    {
        dto.Id = c.Id;
        dto.ReferenceNumber = c.ReferenceNumber;
        dto.Source = c.Source;
        dto.PatientDisplayName = c.PatientDisplayName;
        dto.IsUnidentified = c.IsUnidentified;
        dto.PatientUnconscious = c.PatientUnconscious;
        dto.Category = c.Category;
        dto.Priority = c.Priority;
        dto.Status = c.Status;
        dto.CoverageStatus = c.CoverageStatus;
        dto.ReferralStatus = c.ReferralStatus;
        dto.GopStatus = c.GopStatus;
        dto.TreatmentStatus = c.TreatmentStatus;
        dto.EvacuationStatus = c.EvacuationStatus;
        dto.CountryCode = c.CountryCode;
        if (countries.TryGetValue(c.CountryCode, out var country))
        {
            dto.CountryNameEn = country.NameEn;
            dto.CountryNameAr = country.NameAr;
        }
        dto.City = c.City;
        dto.ReportedAt = c.ReportedAt;
        dto.AcknowledgedAt = c.AcknowledgedAt;
        dto.AssignedOfficerId = c.AssignedOfficerId;
        dto.AssignedOfficerName = c.AssignedOfficerName;
        dto.InsuranceCompanyId = c.InsuranceCompanyId;
        if (c.InsuranceCompanyId.HasValue && insurers.TryGetValue(c.InsuranceCompanyId.Value, out var ins)) dto.InsuranceCompanyName = ins.NameEn;
        if (c.HospitalId.HasValue && hospitals.TryGetValue(c.HospitalId.Value, out var h)) dto.HospitalName = h.NameEn;
        dto.LastUpdatedAt = c.LastModificationTime ?? c.CreationTime;
        dto.PotentialDuplicateOfCaseId = c.PotentialDuplicateOfCaseId;
        dto.Latitude = c.Latitude;
        dto.Longitude = c.Longitude;
    }

    public static HospitalDto MapHospital(Hospital h, double? distanceKm = null) => new()
    {
        Id = h.Id,
        Code = h.Code,
        NameEn = h.NameEn,
        NameAr = h.NameAr,
        CountryCode = h.CountryCode,
        City = h.City,
        Address = h.Address,
        Phone = h.Phone,
        Latitude = h.Latitude,
        Longitude = h.Longitude,
        IsPartner = h.IsPartner,
        AcceptsGop = h.AcceptsGop,
        HasEmergencyDepartment = h.HasEmergencyDepartment,
        IsReceivingFacilityInKingdom = h.IsReceivingFacilityInKingdom,
        Specialties = h.Specialties,
        DistanceKm = distanceKm,
        IsFictional = h.IsFictional
    };

    public async Task<GopDto> MapGopAsync(GuaranteeOfPayment g, IReadOnlyDictionary<Guid, InsuranceCompany>? insurers = null)
    {
        InsuranceCompany? ins = null;
        if (insurers is not null) insurers.TryGetValue(g.InsuranceCompanyId, out ins);
        ins ??= await _insurers.FindAsync(g.InsuranceCompanyId);
        var h = await _hospitals.FindAsync(g.HospitalId);
        return new GopDto
        {
            Id = g.Id,
            Reference = g.Reference,
            CaseId = g.CaseId,
            CaseReference = g.CaseReference,
            InsuranceCompanyId = g.InsuranceCompanyId,
            InsurerName = ins?.NameEn,
            HospitalId = g.HospitalId,
            HospitalName = h?.NameEn,
            Status = g.Status,
            RequestedAmount = g.RequestedAmount,
            ApprovedAmount = g.ApprovedAmount,
            Currency = g.Currency,
            CoveredServices = g.CoveredServices,
            RequestedAt = g.RequestedAt,
            IssueDate = g.IssueDate,
            ValidFrom = g.ValidFrom,
            ValidUntil = g.ValidUntil,
            IssuedByName = g.IssuedByName,
            RejectionReason = g.RejectionReason,
            ExternalReference = g.ExternalReference,
            DocumentAttachmentId = g.DocumentAttachmentId,
            IsDemonstration = g.IsDemonstration
        };
    }

    public async Task<EvacuationDto> MapEvacuationAsync(MedicalEvacuation e, ActorScope actor)
    {
        var provider = e.TransportProviderId.HasValue ? await _providers.FindAsync(e.TransportProviderId.Value) : null;
        var receiving = e.ReceivingHospitalId.HasValue ? await _hospitals.FindAsync(e.ReceivingHospitalId.Value) : null;
        var clinical = actor.IsNationalOperations || actor.IsInsurer || actor.IsAssistanceProvider || actor.HasRole(MaakomRoles.ExceptionalCoverageApprover);
        var dto = new EvacuationDto
        {
            Id = e.Id,
            CaseId = e.CaseId,
            Status = e.Status,
            Milestone = e.Milestone,
            PlannedMode = e.PlannedMode,
            Reason = clinical ? e.Reason : "Medical repatriation",
            MedicalEscortRequired = e.MedicalEscortRequired,
            TransportProviderId = e.TransportProviderId,
            TransportProviderName = provider?.NameEn,
            ProviderReference = e.ProviderReference,
            ReceivingHospitalId = e.ReceivingHospitalId,
            ReceivingHospitalName = receiving?.NameEn,
            ReceivingHospitalConfirmed = e.ReceivingHospitalConfirmed,
            DepartureLocation = e.DepartureLocation,
            DepartureCountryCode = e.DepartureCountryCode,
            Destination = e.Destination,
            FitToFly = e.FitToFly,
            FinancialApproval = e.FinancialApproval,
            FinancialApprovalReference = actor.IsEmbassy || actor.IsCitizen ? null : e.FinancialApprovalReference,
            FinancialApprovedBy = actor.IsEmbassy || actor.IsCitizen ? null : e.FinancialApprovedBy,
            RequestedAt = e.RequestedAt,
            EstimatedDeparture = e.EstimatedDeparture,
            EstimatedArrival = e.EstimatedArrival,
            ActualDeparture = e.ActualDeparture,
            ActualArrival = e.ActualArrival,
            CompletedAt = e.CompletedAt,
            LatestUpdate = e.LatestUpdate,
            LatestUpdateAt = e.LatestUpdateAt,
            CancellationReason = e.CancellationReason,
            Segments = e.Segments.OrderBy(s => s.Sequence).Select(s => new EvacuationSegmentDto
            {
                Id = s.Id, Sequence = s.Sequence, Mode = s.Mode, FromLocation = s.FromLocation, FromCountryCode = s.FromCountryCode,
                ToLocation = s.ToLocation, ToCountryCode = s.ToCountryCode, ScheduledDeparture = s.ScheduledDeparture,
                ScheduledArrival = s.ScheduledArrival, ActualDeparture = s.ActualDeparture, ActualArrival = s.ActualArrival,
                TransportReference = s.TransportReference, MedicalEscort = s.MedicalEscort, Status = s.Status
            }).ToList(),
            MissingForApproval = e.Status is EvacuationStatus.Requested or EvacuationStatus.MedicalReview ? e.MissingPrerequisitesFor(EvacuationStatus.Approved).ToList() : new(),
            MissingForScheduling = e.Status == EvacuationStatus.Approved ? e.MissingPrerequisitesFor(EvacuationStatus.Scheduled).ToList() : new()
        };
        if (clinical || actor.IsMedicalReviewer)
        {
            dto.Clearances = (await _clearances.GetListAsync(x => x.EvacuationId == e.Id)).OrderByDescending(x => x.AssessedAt).Select(x => new MedicalClearanceDto
            {
                Id = x.Id, Decision = x.Decision, ClinicianName = x.ClinicianName, ClinicianLicense = x.ClinicianLicense,
                ClinicianOrganization = x.ClinicianOrganization, AssessedAt = x.AssessedAt, Conditions = x.Conditions, Notes = x.Notes
            }).ToList();
        }
        return dto;
    }

    public static SlaInstanceDto MapSla(SlaInstance s, IReadOnlyDictionary<Guid, SlaPolicy> policies) => new()
    {
        Id = s.Id,
        PolicyCode = s.PolicyCode,
        PolicyNameEn = policies.TryGetValue(s.PolicyId, out var p) ? p.NameEn : s.PolicyCode,
        PolicyNameAr = policies.TryGetValue(s.PolicyId, out var p2) ? p2.NameAr : s.PolicyCode,
        Action = s.Action.ToString(),
        Iteration = s.Iteration,
        StartedAt = s.StartedAt,
        WarningAt = s.WarningAt,
        DueAt = s.DueAt,
        Status = s.Status.ToString(),
        MetAt = s.MetAt,
        BreachedAt = s.BreachedAt,
        ElapsedSeconds = s.ElapsedSeconds,
        AccelerationFactor = s.AccelerationFactor
    };

    public static EscalationDto MapEscalation(Escalation e, string? reference) => new()
    {
        Id = e.Id,
        CaseId = e.CaseId,
        CaseReference = reference,
        Type = e.Type,
        Status = e.Status,
        Level = e.Level,
        Reason = e.Reason,
        TargetRole = e.TargetRole,
        RaisedAt = e.RaisedAt,
        AcknowledgedAt = e.AcknowledgedAt,
        ResolvedAt = e.ResolvedAt,
        ResolutionNotes = e.ResolutionNotes
    };

    public static ExceptionalRequestDto MapExceptional(ExceptionalCoverageRequest x, EmergencyCase? c) => new()
    {
        Id = x.Id,
        Reference = x.Reference,
        CaseId = x.CaseId,
        CaseReference = x.CaseReference,
        Reason = x.Reason,
        Justification = x.Justification,
        EstimatedAmount = x.EstimatedAmount,
        Currency = x.Currency,
        Status = x.Status.ToString(),
        RequestedByName = x.RequestedByName,
        SubmittedAt = x.SubmittedAt,
        ReviewerName = x.ReviewerName,
        DecidedAt = x.DecidedAt,
        DecisionReason = x.DecisionReason,
        ApprovedAmount = x.ApprovedAmount,
        FinancialAuthorizationReference = x.FinancialAuthorizationReference,
        FundingSource = x.FundingSource,
        PatientDisplayName = c?.PatientDisplayName,
        CountryCode = c?.CountryCode,
        CoverageDecisionReason = c?.CoverageDecisionReason
    };

    public static AttachmentDto MapAttachment(Attachment a) => new()
    {
        Id = a.Id,
        CaseId = a.CaseId,
        FileName = a.FileName,
        ContentType = a.ContentType,
        SizeBytes = a.SizeBytes,
        Category = a.Category,
        IsMedical = a.IsMedical,
        Visibility = a.Visibility,
        UploadedByName = a.UploadedByName,
        Description = a.Description,
        CreationTime = a.CreationTime,
        DownloadUrl = $"/api/app/document/{a.Id}/download"
    };
}
