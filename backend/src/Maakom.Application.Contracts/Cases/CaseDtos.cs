using System.ComponentModel.DataAnnotations;
using Maakom.Communication;
using Maakom.Documents;
using Maakom.Evacuation;
using Maakom.Hospitals;
using Maakom.Insurance;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Entities;

namespace Maakom.Cases;

public class CaseSummaryDto : EntityDto<Guid>
{
    public string ReferenceNumber { get; set; } = default!;
    public CaseSource Source { get; set; }
    public string PatientDisplayName { get; set; } = default!;
    public bool IsUnidentified { get; set; }
    public bool PatientUnconscious { get; set; }
    public EmergencyCategory Category { get; set; }
    public CasePriority Priority { get; set; }
    public EmergencyCaseStatus Status { get; set; }
    public CoverageVerificationStatus CoverageStatus { get; set; }
    public InsuranceReferralStatus ReferralStatus { get; set; }
    public GopStatus GopStatus { get; set; }
    public TreatmentStatus TreatmentStatus { get; set; }
    public EvacuationStatus EvacuationStatus { get; set; }
    public string CountryCode { get; set; } = default!;
    public string? CountryNameEn { get; set; }
    public string? CountryNameAr { get; set; }
    public string? City { get; set; }
    public DateTime ReportedAt { get; set; }
    public DateTime? AcknowledgedAt { get; set; }
    public Guid? AssignedOfficerId { get; set; }
    public string? AssignedOfficerName { get; set; }
    public Guid? InsuranceCompanyId { get; set; }
    public string? InsuranceCompanyName { get; set; }
    public string? HospitalName { get; set; }
    public DateTime LastUpdatedAt { get; set; }
    public bool HasSlaBreach { get; set; }
    public bool HasSlaWarning { get; set; }
    public int OpenEscalations { get; set; }
    public Guid? PotentialDuplicateOfCaseId { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
}

public class CitizenBriefDto
{
    public Guid Id { get; set; }
    public string FullNameEn { get; set; } = default!;
    public string FullNameAr { get; set; } = default!;
    /// <summary>Masked unless the caller is national operations staff.</summary>
    public string NationalId { get; set; } = default!;
    public string? PhoneNumber { get; set; }
    public string? Email { get; set; }
    public DateOnly DateOfBirth { get; set; }
    public string Gender { get; set; } = default!;
    public string? PassportNumber { get; set; }
    public string? BloodType { get; set; }
    /// <summary>Only for operations / clinical roles and the patient.</summary>
    public string? MedicalNotes { get; set; }
    public string PreferredLanguage { get; set; } = "ar";
    public List<EmergencyContactDto> EmergencyContacts { get; set; } = new();
}

public class CoverageBriefDto
{
    public Guid Id { get; set; }
    public string CertificateNumber { get; set; } = default!;
    public CitizenCoverageStatus Status { get; set; }
    public string? PolicyCode { get; set; }
    public string? PolicyNameEn { get; set; }
    public string? PolicyNameAr { get; set; }
    public string? InsurerNameEn { get; set; }
    public string? InsurerNameAr { get; set; }
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public string? DestinationCountryCode { get; set; }
}

public class CaseDetailDto : CaseSummaryDto, IHasConcurrencyStamp
{
    public string? Description { get; set; }
    public string? LocationText { get; set; }
    public double? LocationAccuracyMeters { get; set; }
    public string? AlternativePhone { get; set; }
    public string? ReportedHospitalName { get; set; }
    public string? UnidentifiedDescription { get; set; }
    public string? PatientPassportNumber { get; set; }
    public CitizenBriefDto? Citizen { get; set; }
    public CoverageBriefDto? Coverage { get; set; }
    public string? CoverageDecisionReason { get; set; }
    public string? ExternalInsurerReference { get; set; }
    public string? ExternalAssistanceReference { get; set; }
    public Guid? AssistanceProviderId { get; set; }
    public string? AssistanceProviderName { get; set; }
    public HospitalDto? Hospital { get; set; }
    public HospitalAdmissionDto? Admission { get; set; }
    public List<GopDto> Gops { get; set; } = new();
    public EvacuationDto? Evacuation { get; set; }
    public Guid? EmbassyOrganizationId { get; set; }
    public string? EmbassyName { get; set; }
    public string? ResolutionSummary { get; set; }
    public string? CancellationReason { get; set; }
    public DateTime? FirstCitizenContactAt { get; set; }
    public DateTime? ReferredAt { get; set; }
    public DateTime? InsurerAcknowledgedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public int ReopenCount { get; set; }
    public string? LocalTimeZone { get; set; }
    public string? LocalEmergencyNumber { get; set; }
    public List<SlaInstanceDto> Sla { get; set; } = new();
    public List<EscalationDto> Escalations { get; set; } = new();
    public List<ExceptionalRequestDto> ExceptionalRequests { get; set; } = new();
    public List<CaseAssignmentDto> Assignments { get; set; } = new();
    public List<ConsularAssistanceDto> ConsularAssistance { get; set; } = new();
    /// <summary>Actions the caller may perform now (UI hint – the backend validates every action again).</summary>
    public List<string> AllowedActions { get; set; } = new();
    /// <summary>Whether the caller sees the full internal view.</summary>
    public string ViewLevel { get; set; } = "Citizen";
    public string ConcurrencyStamp { get; set; } = default!;
}

public class CaseListInput : PagedAndSortedResultRequestDto
{
    public string? Filter { get; set; }
    public EmergencyCaseStatus? Status { get; set; }
    /// <summary>"active" | "closed" | "all"</summary>
    public string? Scope { get; set; }
    public CasePriority? Priority { get; set; }
    public string? CountryCode { get; set; }
    public Guid? InsuranceCompanyId { get; set; }
    public CoverageVerificationStatus? CoverageStatus { get; set; }
    public InsuranceReferralStatus? ReferralStatus { get; set; }
    public GopStatus? GopStatus { get; set; }
    public EvacuationStatus? EvacuationStatus { get; set; }
    public bool? AssignedToMe { get; set; }
    public bool? Unassigned { get; set; }
    public bool? SlaBreached { get; set; }
    public bool? EvacuationActive { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
}

public class CreateSosInput
{
    /// <summary>Client-generated unique id (UUID). Re-submitting the same id returns the same case (idempotency).</summary>
    [Required, StringLength(64, MinimumLength = 8)]
    public string ClientRequestId { get; set; } = default!;
    public DateTime? ClientSubmittedAt { get; set; }
    public EmergencyCategory Category { get; set; } = EmergencyCategory.Other;
    [StringLength(MaakomConsts.MaxDescriptionLength)]
    public string? Description { get; set; }
    [Range(-90, 90)] public double? Latitude { get; set; }
    [Range(-180, 180)] public double? Longitude { get; set; }
    [Range(0, 100000)] public double? AccuracyMeters { get; set; }
    [StringLength(512)] public string? ManualLocation { get; set; }
    [StringLength(2, MinimumLength = 2)] public string? CountryCode { get; set; }
    [StringLength(128)] public string? City { get; set; }
    [StringLength(256)] public string? HospitalName { get; set; }
    [StringLength(MaakomConsts.MaxPhoneLength)] public string? AlternativePhone { get; set; }
    /// <summary>Set when the request is for a registered dependent rather than the citizen.</summary>
    public Guid? DependentId { get; set; }
    public bool IsLifeThreatening { get; set; }
    public bool ViaWeb { get; set; }
}

public class CreateCaseInput
{
    public Guid? CitizenId { get; set; }
    [StringLength(10, MinimumLength = 10)] public string? NationalId { get; set; }
    [StringLength(MaakomConsts.MaxNameLength)] public string? PatientName { get; set; }
    [StringLength(32)] public string? PassportNumber { get; set; }
    public bool IsUnidentified { get; set; }
    public bool PatientUnconscious { get; set; }
    [StringLength(1000)] public string? UnidentifiedDescription { get; set; }
    public EmergencyCategory Category { get; set; } = EmergencyCategory.Other;
    public CasePriority Priority { get; set; } = CasePriority.High;
    [Required, StringLength(MaakomConsts.MaxDescriptionLength)] public string Description { get; set; } = default!;
    [Required, StringLength(2, MinimumLength = 2)] public string CountryCode { get; set; } = default!;
    [StringLength(128)] public string? City { get; set; }
    [StringLength(512)] public string? LocationText { get; set; }
    [Range(-90, 90)] public double? Latitude { get; set; }
    [Range(-180, 180)] public double? Longitude { get; set; }
    public Guid? HospitalId { get; set; }
    [StringLength(256)] public string? HospitalName { get; set; }
    [StringLength(MaakomConsts.MaxPhoneLength)] public string? ContactPhone { get; set; }
    [StringLength(64)] public string? ClientRequestId { get; set; }
}

public class ReasonInput
{
    [Required, StringLength(MaakomConsts.MaxReasonLength, MinimumLength = 3)]
    public string Reason { get; set; } = default!;
}

public class OptionalReasonInput
{
    [StringLength(MaakomConsts.MaxReasonLength)] public string? Reason { get; set; }
}

public class AssignCaseInput
{
    [Required] public Guid OfficerUserId { get; set; }
    [StringLength(MaakomConsts.MaxReasonLength)] public string? Reason { get; set; }
}

public class UpdateCaseDetailsInput : IHasConcurrencyStamp
{
    public EmergencyCategory Category { get; set; }
    [StringLength(MaakomConsts.MaxDescriptionLength)] public string? Description { get; set; }
    [StringLength(128)] public string? City { get; set; }
    [StringLength(512)] public string? LocationText { get; set; }
    [StringLength(MaakomConsts.MaxPhoneLength)] public string? AlternativePhone { get; set; }
    [StringLength(256)] public string? ReportedHospitalName { get; set; }
    [StringLength(32)] public string? PatientPassportNumber { get; set; }
    [StringLength(MaakomConsts.MaxReferenceLength)] public string? ExternalInsurerReference { get; set; }
    [StringLength(MaakomConsts.MaxReferenceLength)] public string? ExternalAssistanceReference { get; set; }
    public string ConcurrencyStamp { get; set; } = default!;
}

public class ChangePriorityInput
{
    public CasePriority Priority { get; set; }
    [Required, StringLength(MaakomConsts.MaxReasonLength, MinimumLength = 3)] public string Reason { get; set; } = default!;
}

public class UpdateLocationInput
{
    [Range(-90, 90)] public double? Latitude { get; set; }
    [Range(-180, 180)] public double? Longitude { get; set; }
    [Range(0, 100000)] public double? AccuracyMeters { get; set; }
    [StringLength(512)] public string? Text { get; set; }
    [StringLength(128)] public string? City { get; set; }
}

public class CitizenContactInput
{
    /// <summary>Phone, Chat, WhatsApp, Embassy...</summary>
    [Required, StringLength(32)] public string Channel { get; set; } = "Phone";
    [Required, StringLength(MaakomConsts.MaxReasonLength)] public string Summary { get; set; } = default!;
    public bool ShareWithCitizen { get; set; } = true;
}

public class RequestDocumentsInput
{
    [Required, StringLength(MaakomConsts.MaxReasonLength)] public string Documents { get; set; } = default!;
    public bool FromCitizen { get; set; } = true;
}

public class AddNoteInput
{
    [Required, StringLength(MaakomConsts.MaxDescriptionLength, MinimumLength = 1)] public string Text { get; set; } = default!;
    public CaseVisibility Visibility { get; set; } = CaseVisibility.Internal;
}

public class CoverageDecisionInput
{
    public CoverageVerificationStatus Decision { get; set; }
    [Required, StringLength(MaakomConsts.MaxReasonLength, MinimumLength = 3)] public string Reason { get; set; } = default!;
}

public class ReferInput
{
    /// <summary>Optional explicit insurer; defaults to the insurer of the citizen's coverage or the allocation strategy.</summary>
    public Guid? InsuranceCompanyId { get; set; }
    [StringLength(MaakomConsts.MaxReasonLength)] public string? Note { get; set; }
}

public class IdentifyPatientInput
{
    [Required, StringLength(10, MinimumLength = 10)] public string NationalId { get; set; } = default!;
}

public class ResolveInput
{
    [Required, StringLength(MaakomConsts.MaxDescriptionLength, MinimumLength = 3)] public string Summary { get; set; } = default!;
}

public class OperationalUpdateInput
{
    [Required, StringLength(MaakomConsts.MaxDescriptionLength, MinimumLength = 2)] public string TextEn { get; set; } = default!;
    [StringLength(MaakomConsts.MaxDescriptionLength)] public string? TextAr { get; set; }
    public CaseVisibility Visibility { get; set; } = CaseVisibility.Citizen;
}

public class TimelineEventDto
{
    public Guid Id { get; set; }
    public string EventType { get; set; } = default!;
    public CaseVisibility Visibility { get; set; }
    public string TitleEn { get; set; } = default!;
    public string TitleAr { get; set; } = default!;
    public string? DescriptionEn { get; set; }
    public string? DescriptionAr { get; set; }
    public DateTime OccurredAt { get; set; }
    public string? ActorName { get; set; }
}

public class StateTransitionDto
{
    public Guid Id { get; set; }
    public CaseStateMachine Machine { get; set; }
    public string FromState { get; set; } = default!;
    public string ToState { get; set; } = default!;
    public string? Reason { get; set; }
    public string? ActorName { get; set; }
    public DateTime OccurredAt { get; set; }
    public string? CorrelationId { get; set; }
}

public class CaseNoteDto
{
    public Guid Id { get; set; }
    public string Text { get; set; } = default!;
    public CaseVisibility Visibility { get; set; }
    public string? AuthorName { get; set; }
    public DateTime CreationTime { get; set; }
}

public class CaseAssignmentDto
{
    public Guid AssigneeUserId { get; set; }
    public string AssigneeName { get; set; } = default!;
    public string? AssignedByName { get; set; }
    public DateTime AssignedAt { get; set; }
    public DateTime? EndedAt { get; set; }
    public string? Reason { get; set; }
    public bool IsCurrent { get; set; }
}

public class SlaInstanceDto
{
    public Guid Id { get; set; }
    public string PolicyCode { get; set; } = default!;
    public string? PolicyNameEn { get; set; }
    public string? PolicyNameAr { get; set; }
    public string Action { get; set; } = default!;
    public int Iteration { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime WarningAt { get; set; }
    public DateTime DueAt { get; set; }
    public string Status { get; set; } = default!;
    public DateTime? MetAt { get; set; }
    public DateTime? BreachedAt { get; set; }
    public double? ElapsedSeconds { get; set; }
    public int AccelerationFactor { get; set; }
}

public class EscalationDto
{
    public Guid Id { get; set; }
    public Guid CaseId { get; set; }
    public string? CaseReference { get; set; }
    public EscalationType Type { get; set; }
    public EscalationStatus Status { get; set; }
    public int Level { get; set; }
    public string Reason { get; set; } = default!;
    public string? TargetRole { get; set; }
    public DateTime RaisedAt { get; set; }
    public DateTime? AcknowledgedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public string? ResolutionNotes { get; set; }
}

public class ExceptionalRequestDto
{
    public Guid Id { get; set; }
    public string Reference { get; set; } = default!;
    public Guid CaseId { get; set; }
    public string CaseReference { get; set; } = default!;
    public string Reason { get; set; } = default!;
    public string Justification { get; set; } = default!;
    public decimal? EstimatedAmount { get; set; }
    public string? Currency { get; set; }
    public string Status { get; set; } = default!;
    public string RequestedByName { get; set; } = default!;
    public DateTime SubmittedAt { get; set; }
    public string? ReviewerName { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? DecisionReason { get; set; }
    public decimal? ApprovedAmount { get; set; }
    public string? FinancialAuthorizationReference { get; set; }
    public string? FundingSource { get; set; }
    public string? PatientDisplayName { get; set; }
    public string? CountryCode { get; set; }
    public string? CoverageDecisionReason { get; set; }
    public List<AttachmentDto> SupportingDocuments { get; set; } = new();
}

public class ConsularAssistanceDto
{
    public Guid Id { get; set; }
    public string AssistanceType { get; set; } = default!;
    public string Details { get; set; } = default!;
    public DateTime PerformedAt { get; set; }
    public string? OfficerName { get; set; }
}

public class OfficerDto
{
    public Guid UserId { get; set; }
    public string Name { get; set; } = default!;
    public string UserName { get; set; } = default!;
    public string Role { get; set; } = default!;
    public int ActiveCases { get; set; }
}

public class AuditEntryDto
{
    public Guid Id { get; set; }
    public DateTime OccurredAt { get; set; }
    public string? ActorName { get; set; }
    public string? ActorRoles { get; set; }
    public string Action { get; set; } = default!;
    public string EntityType { get; set; } = default!;
    public string? EntityId { get; set; }
    public Guid? CaseId { get; set; }
    public string? Details { get; set; }
    public string? Reason { get; set; }
    public string? ClientIp { get; set; }
    public string? CorrelationId { get; set; }
    public bool Succeeded { get; set; }
}

public class EmergencyContactDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = default!;
    public string Relationship { get; set; } = default!;
    public string PhoneNumber { get; set; } = default!;
    public bool IsPrimary { get; set; }
}

// --- Hospital / GOP / evacuation DTOs used inside the case view ---------------------------------

public class HospitalDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = default!;
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public string CountryCode { get; set; } = default!;
    public string City { get; set; } = default!;
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public bool IsPartner { get; set; }
    public bool AcceptsGop { get; set; }
    public bool HasEmergencyDepartment { get; set; }
    public bool IsReceivingFacilityInKingdom { get; set; }
    public string? Specialties { get; set; }
    public double? DistanceKm { get; set; }
    public bool IsFictional { get; set; }
}

public class HospitalAdmissionDto
{
    public Guid Id { get; set; }
    public Guid HospitalId { get; set; }
    public string? HospitalName { get; set; }
    public HospitalAdmissionStatus Status { get; set; }
    public DateTime? RequestedAt { get; set; }
    public DateTime? RespondedAt { get; set; }
    public DateTime? AdmittedAt { get; set; }
    public DateTime? DischargedAt { get; set; }
    public string? Ward { get; set; }
    public string? AttendingPhysician { get; set; }
    public string? ExternalReference { get; set; }
    public string? DeclineReason { get; set; }
}

public class GopDto
{
    public Guid Id { get; set; }
    public string Reference { get; set; } = default!;
    public Guid CaseId { get; set; }
    public string CaseReference { get; set; } = default!;
    public Guid InsuranceCompanyId { get; set; }
    public string? InsurerName { get; set; }
    public Guid HospitalId { get; set; }
    public string? HospitalName { get; set; }
    public GopStatus Status { get; set; }
    public decimal? RequestedAmount { get; set; }
    public decimal? ApprovedAmount { get; set; }
    public string Currency { get; set; } = default!;
    public string? CoveredServices { get; set; }
    public DateTime RequestedAt { get; set; }
    public DateTime? IssueDate { get; set; }
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidUntil { get; set; }
    public string? IssuedByName { get; set; }
    public string? RejectionReason { get; set; }
    public string? ExternalReference { get; set; }
    public Guid? DocumentAttachmentId { get; set; }
    public bool IsDemonstration { get; set; }
}

public class EvacuationDto
{
    public Guid Id { get; set; }
    public Guid CaseId { get; set; }
    public EvacuationStatus Status { get; set; }
    public EvacuationMilestone Milestone { get; set; }
    public TransportMode PlannedMode { get; set; }
    public string Reason { get; set; } = default!;
    public bool MedicalEscortRequired { get; set; }
    public Guid? TransportProviderId { get; set; }
    public string? TransportProviderName { get; set; }
    public string? ProviderReference { get; set; }
    public Guid? ReceivingHospitalId { get; set; }
    public string? ReceivingHospitalName { get; set; }
    public bool ReceivingHospitalConfirmed { get; set; }
    public string? DepartureLocation { get; set; }
    public string? DepartureCountryCode { get; set; }
    public string Destination { get; set; } = default!;
    public FitToFlyDecision FitToFly { get; set; }
    public FinancialApprovalStatus FinancialApproval { get; set; }
    public string? FinancialApprovalReference { get; set; }
    public string? FinancialApprovedBy { get; set; }
    public DateTime RequestedAt { get; set; }
    public DateTime? EstimatedDeparture { get; set; }
    public DateTime? EstimatedArrival { get; set; }
    public DateTime? ActualDeparture { get; set; }
    public DateTime? ActualArrival { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? LatestUpdate { get; set; }
    public DateTime? LatestUpdateAt { get; set; }
    public string? CancellationReason { get; set; }
    public List<EvacuationSegmentDto> Segments { get; set; } = new();
    public List<MedicalClearanceDto> Clearances { get; set; } = new();
    public List<string> MissingForApproval { get; set; } = new();
    public List<string> MissingForScheduling { get; set; } = new();
}

public class EvacuationSegmentDto
{
    public Guid Id { get; set; }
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
}

public class MedicalClearanceDto
{
    public Guid Id { get; set; }
    public FitToFlyDecision Decision { get; set; }
    public string ClinicianName { get; set; } = default!;
    public string? ClinicianLicense { get; set; }
    public string? ClinicianOrganization { get; set; }
    public DateTime AssessedAt { get; set; }
    public string? Conditions { get; set; }
    public string? Notes { get; set; }
}

public class AttachmentDto
{
    public Guid Id { get; set; }
    public Guid? CaseId { get; set; }
    public string FileName { get; set; } = default!;
    public string ContentType { get; set; } = default!;
    public long SizeBytes { get; set; }
    public AttachmentCategory Category { get; set; }
    public bool IsMedical { get; set; }
    public CaseVisibility Visibility { get; set; }
    public string? UploadedByName { get; set; }
    public string? Description { get; set; }
    public DateTime CreationTime { get; set; }
    /// <summary>Relative API path; requires an authorised bearer token.</summary>
    public string DownloadUrl { get; set; } = default!;
}

public class MessageDto
{
    public Guid Id { get; set; }
    public Guid ConversationId { get; set; }
    public Guid CaseId { get; set; }
    public Guid? SenderUserId { get; set; }
    public string SenderName { get; set; } = default!;
    public ParticipantKind SenderKind { get; set; }
    public MessageType Type { get; set; }
    public string? Body { get; set; }
    public AttachmentDto? Attachment { get; set; }
    public string? ClientMessageId { get; set; }
    public DateTime SentAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public DateTime? ReadAt { get; set; }
    public MessageDeliveryStatus Status { get; set; }
    public bool IsMine { get; set; }
}

public class ConversationDto
{
    public Guid Id { get; set; }
    public Guid CaseId { get; set; }
    public ConversationType Type { get; set; }
    public DateTime? LastMessageAt { get; set; }
    public int UnreadCount { get; set; }
}
