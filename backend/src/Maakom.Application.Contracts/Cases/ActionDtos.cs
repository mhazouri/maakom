using System.ComponentModel.DataAnnotations;
using Maakom.Evacuation;

namespace Maakom.Cases;

// ---- Insurer / assistance -------------------------------------------------------------------

public class InsurerDecisionInput
{
    [StringLength(MaakomConsts.MaxReferenceLength)] public string? ExternalReference { get; set; }
    [StringLength(MaakomConsts.MaxReasonLength)] public string? Note { get; set; }
}

public class InsurerRejectInput
{
    [Required, StringLength(MaakomConsts.MaxReasonLength, MinimumLength = 3)] public string Reason { get; set; } = default!;
}

public class RequestInformationInput
{
    [Required, StringLength(MaakomConsts.MaxReasonLength, MinimumLength = 3)] public string Information { get; set; } = default!;
}

public class AssignAssistanceInput
{
    [Required] public Guid AssistanceOrganizationId { get; set; }
    [StringLength(MaakomConsts.MaxReferenceLength)] public string? ExternalReference { get; set; }
}

// ---- Treatment ------------------------------------------------------------------------------

public class SelectHospitalInput
{
    [Required] public Guid HospitalId { get; set; }
    [StringLength(MaakomConsts.MaxReasonLength)] public string? Notes { get; set; }
    /// <summary>When true, an admission request is also sent to the hospital system (simulated).</summary>
    public bool SendAdmissionRequest { get; set; } = true;
}

public class HospitalResponseInput
{
    [StringLength(128)] public string? Ward { get; set; }
    [StringLength(128)] public string? AttendingPhysician { get; set; }
    [StringLength(MaakomConsts.MaxReferenceLength)] public string? ExternalReference { get; set; }
    [StringLength(MaakomConsts.MaxReasonLength)] public string? Notes { get; set; }
}

public class TreatmentStatusInput
{
    public TreatmentStatus Status { get; set; }
    [StringLength(MaakomConsts.MaxReasonLength)] public string? Note { get; set; }
}

// ---- GOP ------------------------------------------------------------------------------------

public class RequestGopInput
{
    public Guid? HospitalId { get; set; }
    [Range(0, 100_000_000)] public decimal? RequestedAmount { get; set; }
    [Required, StringLength(3, MinimumLength = 3)] public string Currency { get; set; } = "EUR";
    [StringLength(1000)] public string? CoveredServices { get; set; }
}

public class ApproveGopInput
{
    [Range(0.01, 100_000_000)] public decimal ApprovedAmount { get; set; }
    [Required, StringLength(3, MinimumLength = 3)] public string Currency { get; set; } = "EUR";
    [StringLength(1000)] public string? CoveredServices { get; set; }
}

public class IssueGopInput
{
    /// <summary>Optional: approve and issue in one step when the GOP is still in Requested / Under review.</summary>
    [Range(0.01, 100_000_000)] public decimal? ApprovedAmount { get; set; }
    [StringLength(3, MinimumLength = 3)] public string? Currency { get; set; }
    [Range(1, 365)] public int ValidityDays { get; set; } = 30;
    [StringLength(1000)] public string? CoveredServices { get; set; }
    [StringLength(MaakomConsts.MaxReferenceLength)] public string? ExternalReference { get; set; }
}

// ---- Evacuation -----------------------------------------------------------------------------

public class RequestEvacuationInput
{
    [Required, StringLength(MaakomConsts.MaxDescriptionLength, MinimumLength = 3)] public string Reason { get; set; } = default!;
    public TransportMode PlannedMode { get; set; } = TransportMode.AirAmbulance;
    public bool MedicalEscortRequired { get; set; }
    [StringLength(256)] public string? DepartureLocation { get; set; }
    [StringLength(256)] public string? Destination { get; set; }
}

public class RecordClearanceInput
{
    public FitToFlyDecision Decision { get; set; }
    [Required, StringLength(MaakomConsts.MaxNameLength, MinimumLength = 3)] public string ClinicianName { get; set; } = default!;
    [StringLength(64)] public string? ClinicianLicense { get; set; }
    [StringLength(MaakomConsts.MaxNameLength)] public string? ClinicianOrganization { get; set; }
    public DateTime? AssessedAt { get; set; }
    [StringLength(1000)] public string? Conditions { get; set; }
    [StringLength(MaakomConsts.MaxDescriptionLength)] public string? Notes { get; set; }
    public Guid? DocumentAttachmentId { get; set; }
}

public class FinancialApprovalInput
{
    public FinancialApprovalStatus Status { get; set; } = FinancialApprovalStatus.Approved;
    [StringLength(MaakomConsts.MaxReferenceLength)] public string? Reference { get; set; }
    [StringLength(MaakomConsts.MaxReasonLength)] public string? Note { get; set; }
}

public class AssignEvacuationProviderInput
{
    [Required] public Guid TransportProviderId { get; set; }
    [StringLength(MaakomConsts.MaxReferenceLength)] public string? ProviderReference { get; set; }
}

public class ConfirmReceivingHospitalInput
{
    [Required] public Guid HospitalId { get; set; }
}

public class AddSegmentInput
{
    public TransportMode Mode { get; set; }
    [Required, StringLength(256)] public string FromLocation { get; set; } = default!;
    [Required, StringLength(2, MinimumLength = 2)] public string FromCountryCode { get; set; } = default!;
    [Required, StringLength(256)] public string ToLocation { get; set; } = default!;
    [Required, StringLength(2, MinimumLength = 2)] public string ToCountryCode { get; set; } = default!;
    public DateTime? ScheduledDeparture { get; set; }
    public DateTime? ScheduledArrival { get; set; }
    [StringLength(64)] public string? TransportReference { get; set; }
    public bool MedicalEscort { get; set; }
}

public class SegmentProgressInput
{
    public EvacuationSegmentStatus Status { get; set; }
}

public class EvacuationProgressInput
{
    /// <summary>PatientPickedUp, TransferredToDeparture, InTransit, ArrivedInSaudiArabia, ReceivingHospitalHandover, Completed</summary>
    public EvacuationMilestone Milestone { get; set; }
    [StringLength(MaakomConsts.MaxReasonLength)] public string? Note { get; set; }
}

public class EvacuationUpdateInput
{
    [Required, StringLength(MaakomConsts.MaxDescriptionLength, MinimumLength = 2)] public string Update { get; set; } = default!;
    public DateTime? EstimatedDeparture { get; set; }
    public DateTime? EstimatedArrival { get; set; }
}

// ---- Exceptional coverage ------------------------------------------------------------------

public class ExceptionalRequestInput
{
    [Required, StringLength(MaakomConsts.MaxReasonLength, MinimumLength = 3)] public string Reason { get; set; } = default!;
    [Required, StringLength(MaakomConsts.MaxDescriptionLength, MinimumLength = 10)] public string Justification { get; set; } = default!;
    [Range(0, 100_000_000)] public decimal? EstimatedAmount { get; set; }
    [StringLength(3, MinimumLength = 3)] public string? Currency { get; set; }
    public List<Guid> SupportingAttachmentIds { get; set; } = new();
}

public class ExceptionalDecisionInput
{
    public bool Approve { get; set; }
    [Required, StringLength(MaakomConsts.MaxReasonLength, MinimumLength = 3)] public string DecisionReason { get; set; } = default!;
    [Range(0, 100_000_000)] public decimal? ApprovedAmount { get; set; }
    [StringLength(MaakomConsts.MaxReferenceLength)] public string? FinancialAuthorizationReference { get; set; }
    [StringLength(256)] public string? FundingSource { get; set; }
}

// ---- Embassy --------------------------------------------------------------------------------

public class ConsularAssistanceInput
{
    [Required, StringLength(64)] public string AssistanceType { get; set; } = default!;
    [Required, StringLength(MaakomConsts.MaxDescriptionLength, MinimumLength = 3)] public string Details { get; set; } = default!;
    public DateTime? PerformedAt { get; set; }
    public bool ShareWithCitizen { get; set; }
}

// ---- Messaging ------------------------------------------------------------------------------

public class SendMessageInput
{
    public Communication.ConversationType ConversationType { get; set; } = Communication.ConversationType.CitizenOperations;
    [StringLength(MaakomConsts.MaxMessageLength)] public string? Body { get; set; }
    public Guid? AttachmentId { get; set; }
    [StringLength(64)] public string? ClientMessageId { get; set; }
}

public class MarkMessagesInput
{
    public Communication.ConversationType ConversationType { get; set; }
    /// <summary>"Delivered" or "Read"</summary>
    [Required] public string Status { get; set; } = "Read";
}
