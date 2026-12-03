using Maakom.Cases;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Entities.Auditing;

namespace Maakom.Evacuation;

/// <summary>
/// Medical evacuation / repatriation. Its status is independent of the emergency case status.
/// Clinical decisions (fit-to-fly) are recorded from authorised clinicians and never derived by the platform.
/// </summary>
public class MedicalEvacuation : FullAuditedAggregateRoot<Guid>
{
    public Guid CaseId { get; private set; }
    public EvacuationStatus Status { get; private set; }
    public EvacuationMilestone Milestone { get; private set; }
    public TransportMode PlannedMode { get; set; }
    public string Reason { get; set; } = default!;
    public bool MedicalEscortRequired { get; set; }
    public Guid? TransportProviderId { get; private set; }
    public string? ProviderReference { get; set; }
    public Guid? ReceivingHospitalId { get; private set; }
    public bool ReceivingHospitalConfirmed { get; private set; }
    public DateTime? ReceivingHospitalConfirmedAt { get; private set; }
    public string? DepartureLocation { get; set; }
    public string? DepartureCountryCode { get; set; }
    public string Destination { get; set; } = "Riyadh, Saudi Arabia";
    public FitToFlyDecision FitToFly { get; private set; }
    public FinancialApprovalStatus FinancialApproval { get; private set; }
    public string? FinancialApprovalReference { get; private set; }
    public string? FinancialApprovedBy { get; private set; }
    public DateTime? FinancialApprovedAt { get; private set; }
    public DateTime RequestedAt { get; private set; }
    public DateTime? EstimatedDeparture { get; set; }
    public DateTime? EstimatedArrival { get; set; }
    public DateTime? ActualDeparture { get; private set; }
    public DateTime? ActualArrival { get; private set; }
    public DateTime? HandoverAt { get; private set; }
    public DateTime? CompletedAt { get; private set; }
    public string? LatestUpdate { get; private set; }
    public DateTime? LatestUpdateAt { get; private set; }
    public string? CancellationReason { get; private set; }
    public List<EvacuationSegment> Segments { get; private set; } = new();

    protected MedicalEvacuation() { }

    public MedicalEvacuation(Guid id, Guid caseId, string reason, TransportMode plannedMode, bool escort, DateTime at) : base(id)
    {
        CaseId = caseId;
        Reason = reason;
        PlannedMode = plannedMode;
        MedicalEscortRequired = escort;
        RequestedAt = at;
        Status = EvacuationStatus.Requested;
        Milestone = EvacuationMilestone.Requested;
        FitToFly = FitToFlyDecision.Pending;
        FinancialApproval = FinancialApprovalStatus.Pending;
    }

    public bool IsActive => CaseStateMachines.IsEvacuationActive(Status);

    public StateChange MoveTo(EvacuationStatus to)
    {
        var from = Status;
        CaseStateMachines.Evacuation.EnsureCanTransition(from, to);
        Status = to;
        return new StateChange(CaseStateMachine.Evacuation, from.ToString(), to.ToString());
    }

    public void StartMedicalAssessment() => Milestone = Max(Milestone, EvacuationMilestone.MedicalAssessment);

    public void RecordFitToFly(FitToFlyDecision decision)
    {
        if (decision == FitToFlyDecision.Pending)
        {
            throw new BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", "A recorded clinical decision is required.");
        }
        FitToFly = decision;
        if (decision == FitToFlyDecision.FitToFlyWithMedicalEscort) MedicalEscortRequired = true;
        Milestone = Max(Milestone, EvacuationMilestone.FitToFlyRecorded);
    }

    public void RecordFinancialApproval(FinancialApprovalStatus status, string? reference, string approver, DateTime at)
    {
        FinancialApproval = status;
        FinancialApprovalReference = reference;
        FinancialApprovedBy = approver;
        FinancialApprovedAt = at;
        if (status == FinancialApprovalStatus.Approved) Milestone = Max(Milestone, EvacuationMilestone.FinancialApproval);
    }

    public bool IsClinicallyCleared => FitToFly is FitToFlyDecision.FitToFly or FitToFlyDecision.FitToFlyWithMedicalEscort;

    public void AssignProvider(Guid providerId, string? reference)
    {
        TransportProviderId = providerId;
        ProviderReference = reference;
        Milestone = Max(Milestone, EvacuationMilestone.ProviderSelected);
    }

    public void ConfirmReceivingHospital(Guid hospitalId, DateTime at)
    {
        ReceivingHospitalId = hospitalId;
        ReceivingHospitalConfirmed = true;
        ReceivingHospitalConfirmedAt = at;
        Milestone = Max(Milestone, EvacuationMilestone.ReceivingHospitalConfirmed);
    }

    public EvacuationSegment AddSegment(Guid segmentId, TransportMode mode, string from, string fromCountry, string to, string toCountry,
        DateTime? departure, DateTime? arrival, string? transportReference, bool escort)
    {
        if (Status is EvacuationStatus.Completed or EvacuationStatus.Cancelled)
        {
            throw new BusinessException(MaakomErrorCodes.EvacuationPrerequisitesMissing).WithData("missing", "evacuation is closed");
        }
        var seg = new EvacuationSegment(segmentId, Id, Segments.Count + 1, mode, from, fromCountry, to, toCountry)
        {
            ScheduledDeparture = departure,
            ScheduledArrival = arrival,
            TransportReference = transportReference,
            MedicalEscort = escort
        };
        Segments.Add(seg);
        Milestone = Max(Milestone, EvacuationMilestone.TransportPlanning);
        RecalculateEstimates();
        return seg;
    }

    public void RecalculateEstimates()
    {
        var ordered = Segments.Where(s => s.Status != EvacuationSegmentStatus.Cancelled).OrderBy(s => s.Sequence).ToList();
        if (ordered.Count == 0) return;
        EstimatedDeparture = ordered.First().ScheduledDeparture ?? EstimatedDeparture;
        EstimatedArrival = ordered.Last().ScheduledArrival ?? EstimatedArrival;
    }

    /// <summary>Returns the list of unmet prerequisites for the requested target status.</summary>
    public IReadOnlyList<string> MissingPrerequisitesFor(EvacuationStatus target)
    {
        var missing = new List<string>();
        if (target == EvacuationStatus.Approved)
        {
            if (!IsClinicallyCleared) missing.Add("fit-to-fly clearance by an authorised clinician");
            if (FinancialApproval != FinancialApprovalStatus.Approved) missing.Add("financial approval");
        }
        if (target == EvacuationStatus.Scheduled)
        {
            if (TransportProviderId is null) missing.Add("evacuation provider");
            if (!ReceivingHospitalConfirmed) missing.Add("receiving hospital confirmation");
            if (!Segments.Any(s => s.Status != EvacuationSegmentStatus.Cancelled)) missing.Add("at least one transport segment");
        }
        return missing;
    }

    public void MarkSegmentsScheduled() => Milestone = Max(Milestone, EvacuationMilestone.SegmentsScheduled);

    public void RecordMilestone(EvacuationMilestone milestone, DateTime at)
    {
        Milestone = Max(Milestone, milestone);
        switch (milestone)
        {
            case EvacuationMilestone.PatientPickedUp:
                ActualDeparture ??= at;
                break;
            case EvacuationMilestone.ArrivedInSaudiArabia:
                ActualArrival = at;
                break;
            case EvacuationMilestone.ReceivingHospitalHandover:
                HandoverAt = at;
                break;
            case EvacuationMilestone.Completed:
                CompletedAt = at;
                break;
        }
    }

    public void PublishUpdate(string update, DateTime at)
    {
        LatestUpdate = update;
        LatestUpdateAt = at;
    }

    public void SetCancellation(string reason) => CancellationReason = reason;

    private static EvacuationMilestone Max(EvacuationMilestone a, EvacuationMilestone b) => (EvacuationMilestone)Math.Max((int)a, (int)b);
}

/// <summary>One leg of an evacuation (ground ambulance, air ambulance, commercial flight...). Supports multiple countries.</summary>
public class EvacuationSegment : Entity<Guid>
{
    public Guid EvacuationId { get; set; }
    public int Sequence { get; set; }
    public TransportMode Mode { get; set; }
    public string FromLocation { get; set; } = default!;
    public string FromCountryCode { get; set; } = default!;
    public string ToLocation { get; set; } = default!;
    public string ToCountryCode { get; set; } = default!;
    public DateTime? ScheduledDeparture { get; set; }
    public DateTime? ScheduledArrival { get; set; }
    public DateTime? ActualDeparture { get; set; }
    public DateTime? ActualArrival { get; set; }
    public string? TransportReference { get; set; }
    public bool MedicalEscort { get; set; }
    public EvacuationSegmentStatus Status { get; set; }

    protected EvacuationSegment() { }

    public EvacuationSegment(Guid id, Guid evacuationId, int sequence, TransportMode mode, string from, string fromCountry, string to, string toCountry) : base(id)
    {
        EvacuationId = evacuationId;
        Sequence = sequence;
        Mode = mode;
        FromLocation = from;
        FromCountryCode = fromCountry.ToUpperInvariant();
        ToLocation = to;
        ToCountryCode = toCountry.ToUpperInvariant();
        Status = EvacuationSegmentStatus.Planned;
    }
}

/// <summary>Clinical assessment recorded by an authorised medical professional (the platform records, it does not decide).</summary>
public class MedicalClearance : CreationAuditedEntity<Guid>
{
    public Guid EvacuationId { get; set; }
    public Guid CaseId { get; set; }
    public FitToFlyDecision Decision { get; set; }
    public string ClinicianName { get; set; } = default!;
    public string? ClinicianLicense { get; set; }
    public string? ClinicianOrganization { get; set; }
    public DateTime AssessedAt { get; set; }
    public string? Conditions { get; set; }
    public string? Notes { get; set; }
    public Guid? DocumentAttachmentId { get; set; }
    public Guid RecordedByUserId { get; set; }

    protected MedicalClearance() { }

    public MedicalClearance(Guid id, Guid evacuationId, Guid caseId, FitToFlyDecision decision, string clinicianName, DateTime assessedAt, Guid recordedBy) : base(id)
    {
        EvacuationId = evacuationId;
        CaseId = caseId;
        Decision = decision;
        ClinicianName = clinicianName;
        AssessedAt = assessedAt;
        RecordedByUserId = recordedBy;
    }
}

public class TransportProvider : FullAuditedAggregateRoot<Guid>
{
    public Guid? OrganizationId { get; set; }
    public string Code { get; set; } = default!;
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public TransportProviderType Type { get; set; }
    public string? CountriesServed { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsFictional { get; set; } = true;

    protected TransportProvider() { }

    public TransportProvider(Guid id, string code, string nameEn, string nameAr, TransportProviderType type) : base(id)
    {
        Code = code;
        NameEn = nameEn;
        NameAr = nameAr;
        Type = type;
    }
}
