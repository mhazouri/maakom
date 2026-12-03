using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace Maakom.Cases;

/// <summary>Result of a single state-machine transition, recorded in the transition history.</summary>
public readonly record struct StateChange(CaseStateMachine Machine, string From, string To);

/// <summary>
/// Emergency case aggregate. Holds six independent, coordinated lifecycles (case, coverage, referral, GOP, treatment, evacuation).
/// All transitions are validated here; the application layer can never set a status directly.
/// Optimistic concurrency is enforced through the ABP concurrency stamp.
/// </summary>
public class EmergencyCase : FullAuditedAggregateRoot<Guid>
{
    public string ReferenceNumber { get; private set; } = default!;
    /// <summary>Client-generated identifier used for idempotent submission (unique per reporting user).</summary>
    public string? ClientRequestId { get; private set; }
    public CaseSource Source { get; private set; }
    public Guid? ReportedByUserId { get; private set; }
    public Guid? ReportedByOrganizationId { get; private set; }

    // Patient
    public Guid? CitizenId { get; private set; }
    public Guid? DependentId { get; private set; }
    public bool IsUnidentified { get; private set; }
    public bool PatientUnconscious { get; private set; }
    public string PatientDisplayName { get; private set; } = default!;
    public string? PatientPassportNumber { get; set; }
    public string? UnidentifiedDescription { get; set; }
    public DateTime? IdentityVerifiedAt { get; private set; }

    // Emergency details
    public EmergencyCategory Category { get; set; }
    public CasePriority Priority { get; private set; }
    public string? Description { get; set; }
    public string CountryCode { get; private set; } = default!;
    public string? City { get; set; }
    public string? LocationText { get; set; }
    public double? Latitude { get; private set; }
    public double? Longitude { get; private set; }
    public double? LocationAccuracyMeters { get; private set; }
    public string? AlternativePhone { get; set; }
    public string? ReportedHospitalName { get; set; }
    public DateTime? ClientSubmittedAt { get; private set; }

    // Lifecycles
    public EmergencyCaseStatus Status { get; private set; }
    public CoverageVerificationStatus CoverageStatus { get; private set; }
    public InsuranceReferralStatus ReferralStatus { get; private set; }
    public GopStatus GopStatus { get; private set; }
    public TreatmentStatus TreatmentStatus { get; private set; }
    public EvacuationStatus EvacuationStatus { get; private set; }

    // Assignment and parties
    public Guid? AssignedOfficerId { get; private set; }
    public string? AssignedOfficerName { get; private set; }
    public Guid? InsuranceCompanyId { get; private set; }
    public Guid? AssistanceProviderId { get; private set; }
    public Guid? HospitalId { get; private set; }
    public Guid? EmbassyOrganizationId { get; private set; }
    public Guid? CitizenCoverageId { get; private set; }
    public string? CoverageDecisionReason { get; private set; }
    public string? ExternalInsurerReference { get; set; }
    public string? ExternalAssistanceReference { get; set; }
    public Guid? PotentialDuplicateOfCaseId { get; set; }

    // Milestones
    public DateTime ReportedAt { get; private set; }
    public DateTime? AcknowledgedAt { get; private set; }
    public DateTime? AssignedAt { get; private set; }
    public DateTime? FirstCitizenContactAt { get; private set; }
    public DateTime? ReferredAt { get; private set; }
    public DateTime? InsurerAcknowledgedAt { get; private set; }
    public DateTime? LastCitizenUpdateAt { get; private set; }
    public DateTime? ResolvedAt { get; private set; }
    public DateTime? ClosedAt { get; private set; }
    public DateTime? CancelledAt { get; private set; }
    public string? ResolutionSummary { get; private set; }
    public string? CancellationReason { get; private set; }
    public int ReopenCount { get; private set; }

    protected EmergencyCase() { }

    public EmergencyCase(
        Guid id,
        string referenceNumber,
        CaseSource source,
        string countryCode,
        string patientDisplayName,
        EmergencyCategory category,
        CasePriority priority,
        DateTime reportedAt) : base(id)
    {
        ReferenceNumber = Check.NotNullOrWhiteSpace(referenceNumber, nameof(referenceNumber));
        Source = source;
        CountryCode = Check.NotNullOrWhiteSpace(countryCode, nameof(countryCode)).ToUpperInvariant();
        PatientDisplayName = patientDisplayName;
        Category = category;
        Priority = priority;
        ReportedAt = reportedAt;
        Status = EmergencyCaseStatus.New;
        CoverageStatus = CoverageVerificationStatus.Pending;
        ReferralStatus = InsuranceReferralStatus.NotReferred;
        GopStatus = GopStatus.NotRequired;
        TreatmentStatus = TreatmentStatus.Pending;
        EvacuationStatus = EvacuationStatus.NotRequired;
    }

    public bool IsActive => CaseStateMachines.IsActive(Status);

    public void SetReporter(Guid? userId, Guid? organizationId, string? clientRequestId, DateTime? clientSubmittedAt)
    {
        ReportedByUserId = userId;
        ReportedByOrganizationId = organizationId;
        ClientRequestId = clientRequestId;
        ClientSubmittedAt = clientSubmittedAt;
    }

    public void SetPatient(Guid? citizenId, Guid? dependentId, string displayName, bool unidentified, bool unconscious)
    {
        CitizenId = citizenId;
        DependentId = dependentId;
        PatientDisplayName = displayName;
        IsUnidentified = unidentified;
        PatientUnconscious = unconscious;
    }

    /// <summary>Links a previously unidentified patient to a verified citizen profile.</summary>
    public void IdentifyPatient(Guid citizenId, string displayName, DateTime at)
    {
        CitizenId = citizenId;
        PatientDisplayName = displayName;
        IsUnidentified = false;
        IdentityVerifiedAt = at;
    }

    public void SetLocation(double? latitude, double? longitude, double? accuracy, string? text, string? city)
    {
        if (latitude is < -90 or > 90 || longitude is < -180 or > 180)
        {
            throw new BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", "Coordinates are out of range.");
        }
        Latitude = latitude;
        Longitude = longitude;
        LocationAccuracyMeters = accuracy;
        if (!string.IsNullOrWhiteSpace(text)) LocationText = text;
        if (!string.IsNullOrWhiteSpace(city)) City = city;
    }

    public void ChangeCountry(string countryCode) => CountryCode = countryCode.ToUpperInvariant();

    public void SetPriority(CasePriority priority) => Priority = priority;

    public void SetEmbassy(Guid? embassyOrganizationId) => EmbassyOrganizationId = embassyOrganizationId;

    public void LinkCoverage(Guid? citizenCoverageId) => CitizenCoverageId = citizenCoverageId;

    public void SetHospital(Guid? hospitalId) => HospitalId = hospitalId;

    public void SetAssistanceProvider(Guid? organizationId, string? externalReference)
    {
        AssistanceProviderId = organizationId;
        ExternalAssistanceReference = externalReference;
    }

    // ---- Case lifecycle -------------------------------------------------------------------

    public StateChange ChangeStatus(EmergencyCaseStatus to, DateTime at)
    {
        var from = Status;
        CaseStateMachines.Case.EnsureCanTransition(from, to);
        Status = to;
        switch (to)
        {
            case EmergencyCaseStatus.Acknowledged:
                AcknowledgedAt ??= at;
                break;
            case EmergencyCaseStatus.Assigned:
                AcknowledgedAt ??= at;
                break;
            case EmergencyCaseStatus.Resolved:
                ResolvedAt = at;
                break;
            case EmergencyCaseStatus.Closed:
                ClosedAt = at;
                break;
            case EmergencyCaseStatus.Cancelled:
                CancelledAt = at;
                break;
            case EmergencyCaseStatus.InProgress when from is EmergencyCaseStatus.Resolved or EmergencyCaseStatus.Closed:
                ReopenCount++;
                ResolvedAt = null;
                ClosedAt = null;
                break;
        }
        return new StateChange(CaseStateMachine.Case, from.ToString(), to.ToString());
    }

    public void AssignOfficer(Guid officerId, string officerName, DateTime at)
    {
        EnsureActive();
        AssignedOfficerId = officerId;
        AssignedOfficerName = officerName;
        AssignedAt = at;
    }

    public void SetResolution(string summary) => ResolutionSummary = summary;
    public void SetCancellationReason(string reason) => CancellationReason = reason;

    public bool CanBeReopened(DateTime now, int reopenWindowDays) =>
        Status == EmergencyCaseStatus.Resolved
        || (Status == EmergencyCaseStatus.Closed && ClosedAt.HasValue && (now - ClosedAt.Value).TotalDays <= reopenWindowDays);

    public void RecordCitizenContact(DateTime at)
    {
        FirstCitizenContactAt ??= at;
        LastCitizenUpdateAt = at;
    }

    public void RecordCitizenUpdate(DateTime at) => LastCitizenUpdateAt = at;

    // ---- Coverage -------------------------------------------------------------------------

    public StateChange ChangeCoverageStatus(CoverageVerificationStatus to, string? reason)
    {
        var from = CoverageStatus;
        CaseStateMachines.Coverage.EnsureCanTransition(from, to);
        CoverageStatus = to;
        CoverageDecisionReason = reason;
        return new StateChange(CaseStateMachine.Coverage, from.ToString(), to.ToString());
    }

    // ---- Insurance referral ---------------------------------------------------------------

    public StateChange Refer(Guid insuranceCompanyId, DateTime at)
    {
        EnsureActive();
        var change = ChangeReferral(InsuranceReferralStatus.Referred);
        InsuranceCompanyId = insuranceCompanyId;
        ReferredAt = at;
        InsurerAcknowledgedAt = null;
        ExternalInsurerReference = null;
        return change;
    }

    public StateChange ChangeReferral(InsuranceReferralStatus to, DateTime? at = null)
    {
        var from = ReferralStatus;
        CaseStateMachines.Referral.EnsureCanTransition(from, to);
        ReferralStatus = to;
        if (to is InsuranceReferralStatus.Acknowledged or InsuranceReferralStatus.Accepted && at.HasValue)
        {
            InsurerAcknowledgedAt ??= at;
        }
        return new StateChange(CaseStateMachine.Referral, from.ToString(), to.ToString());
    }

    // ---- GOP / treatment / evacuation -----------------------------------------------------

    public StateChange ChangeGopStatus(GopStatus to)
    {
        var from = GopStatus;
        CaseStateMachines.Gop.EnsureCanTransition(from, to);
        GopStatus = to;
        return new StateChange(CaseStateMachine.Gop, from.ToString(), to.ToString());
    }

    public StateChange ChangeTreatmentStatus(TreatmentStatus to)
    {
        var from = TreatmentStatus;
        CaseStateMachines.Treatment.EnsureCanTransition(from, to);
        TreatmentStatus = to;
        return new StateChange(CaseStateMachine.Treatment, from.ToString(), to.ToString());
    }

    public StateChange ChangeEvacuationStatus(EvacuationStatus to)
    {
        var from = EvacuationStatus;
        CaseStateMachines.Evacuation.EnsureCanTransition(from, to);
        EvacuationStatus = to;
        return new StateChange(CaseStateMachine.Evacuation, from.ToString(), to.ToString());
    }

    public void EnsureActive()
    {
        if (!IsActive)
        {
            throw new BusinessException(MaakomErrorCodes.CaseNotActive);
        }
    }
}
