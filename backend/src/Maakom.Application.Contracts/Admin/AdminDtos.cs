using System.ComponentModel.DataAnnotations;
using Maakom.Cases;
using Maakom.Evacuation;
using Maakom.Insurance;
using Maakom.Integration;
using Maakom.Notifications;
using Maakom.Organizations;
using Maakom.Sla;

namespace Maakom.Admin;

public class OrganizationDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = default!;
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public OrganizationType Type { get; set; }
    public string? CountryCode { get; set; }
    public string? City { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public bool IsFictional { get; set; }
    public bool IsActive { get; set; }
    public List<string> Jurisdiction { get; set; } = new();
    public int MemberCount { get; set; }
}

public class CreateUpdateOrganizationInput
{
    [Required, StringLength(32)] public string Code { get; set; } = default!;
    [Required, StringLength(MaakomConsts.MaxNameLength)] public string NameEn { get; set; } = default!;
    [Required, StringLength(MaakomConsts.MaxNameLength)] public string NameAr { get; set; } = default!;
    public OrganizationType Type { get; set; }
    [StringLength(2)] public string? CountryCode { get; set; }
    [StringLength(128)] public string? City { get; set; }
    [StringLength(MaakomConsts.MaxPhoneLength)] public string? Phone { get; set; }
    [EmailAddress] public string? Email { get; set; }
    public bool IsActive { get; set; } = true;
    public List<string> Jurisdiction { get; set; } = new();
}

public class UserDto
{
    public Guid Id { get; set; }
    public string UserName { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public bool IsActive { get; set; }
    public List<string> Roles { get; set; } = new();
    public Guid? OrganizationId { get; set; }
    public string? OrganizationName { get; set; }
    public bool IsLockedOut { get; set; }
}

public class CreateUserInput
{
    [Required, StringLength(64, MinimumLength = 3)] public string UserName { get; set; } = default!;
    [Required, StringLength(MaakomConsts.MaxNameLength)] public string Name { get; set; } = default!;
    [Required, EmailAddress] public string Email { get; set; } = default!;
    [StringLength(MaakomConsts.MaxPhoneLength)] public string? PhoneNumber { get; set; }
    [Required, StringLength(128, MinimumLength = 10)] public string Password { get; set; } = default!;
    [Required, MinLength(1)] public List<string> Roles { get; set; } = new();
    public Guid? OrganizationId { get; set; }
}

public class UpdateUserInput
{
    [Required, StringLength(MaakomConsts.MaxNameLength)] public string Name { get; set; } = default!;
    [Required, EmailAddress] public string Email { get; set; } = default!;
    [StringLength(MaakomConsts.MaxPhoneLength)] public string? PhoneNumber { get; set; }
    public bool IsActive { get; set; } = true;
    [Required, MinLength(1)] public List<string> Roles { get; set; } = new();
    public Guid? OrganizationId { get; set; }
}

public class RolePermissionsDto
{
    public string Role { get; set; } = default!;
    public List<string> Permissions { get; set; } = new();
    public int UserCount { get; set; }
}

public class PermissionMatrixDto
{
    public List<string> AllPermissions { get; set; } = new();
    public List<RolePermissionsDto> Roles { get; set; } = new();
}

public class PlatformSettingsDto
{
    public int SlaAccelerationFactor { get; set; }
    public InsurerAllocationStrategy InsurerAllocationStrategy { get; set; }
    public string DefaultInsurerCode { get; set; } = default!;
    public int CoverageReturnGraceHours { get; set; }
    public bool CoverageAutoActivation { get; set; }
    public int CrashConfirmationSeconds { get; set; }
    public bool CrashAutoCreateOnTimeout { get; set; }
    public int AttachmentMaxSizeMb { get; set; }
    public int RetentionClosedCaseLocationDays { get; set; }
    public int RetentionCaseYears { get; set; }
    public string ExceptionalFundingModel { get; set; } = default!;
    public string ReportingCurrency { get; set; } = default!;
}

public class UpdatePlatformSettingsInput : PlatformSettingsDto
{
}

public class SlaPolicyDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = default!;
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public SlaAction Action { get; set; }
    public CasePriority? AppliesToPriority { get; set; }
    public CasePriority? ExcludesPriority { get; set; }
    public int TargetSeconds { get; set; }
    public int WarningPercent { get; set; }
    public bool IsRecurring { get; set; }
    public bool NotifySupervisor { get; set; }
    public bool NotifyInsurer { get; set; }
    public bool IsActive { get; set; }
}

public class UpdateSlaPolicyInput
{
    [Range(1, 7 * 24 * 3600)] public int TargetSeconds { get; set; }
    [Range(1, 100)] public int WarningPercent { get; set; }
    public bool IsRecurring { get; set; }
    public bool NotifyInsurer { get; set; }
    public bool IsActive { get; set; }
}

public class InsuranceCompanyDto
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public string Code { get; set; } = default!;
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public string? LicenseNumber { get; set; }
    public bool IsActive { get; set; }
    public int PoolShare { get; set; }
    public string? OperationsPhone { get; set; }
    public string? OperationsEmail { get; set; }
    public bool IsFictional { get; set; }
}

public class UpdateInsuranceCompanyInput
{
    public bool IsActive { get; set; }
    [Range(0, 100)] public int PoolShare { get; set; }
    [StringLength(MaakomConsts.MaxPhoneLength)] public string? OperationsPhone { get; set; }
    [EmailAddress] public string? OperationsEmail { get; set; }
}

public class UpdatePolicyInput
{
    [Required, StringLength(MaakomConsts.MaxNameLength)] public string NameEn { get; set; } = default!;
    [Required, StringLength(MaakomConsts.MaxNameLength)] public string NameAr { get; set; } = default!;
    [StringLength(2000)] public string? DescriptionEn { get; set; }
    [StringLength(2000)] public string? DescriptionAr { get; set; }
    public InsurancePolicyStatus Status { get; set; }
    [Range(0, 100_000_000)] public decimal OverallLimit { get; set; }
    [Required, StringLength(3, MinimumLength = 3)] public string Currency { get; set; } = "SAR";
    [Range(1, 365)] public int MaxTripDays { get; set; }
    public CoverageTerminationRule TerminationRule { get; set; }
    [Range(0, 720)] public int ReturnGraceHours { get; set; }
    [Range(0, 120)] public int MinimumAgeYears { get; set; }
}

public class CreateUpdateBenefitInput
{
    [Required, StringLength(32)] public string Code { get; set; } = default!;
    [Required, StringLength(MaakomConsts.MaxNameLength)] public string NameEn { get; set; } = default!;
    [Required, StringLength(MaakomConsts.MaxNameLength)] public string NameAr { get; set; } = default!;
    [StringLength(1000)] public string? DescriptionEn { get; set; }
    [StringLength(1000)] public string? DescriptionAr { get; set; }
    [Range(0, 100_000_000)] public decimal? LimitAmount { get; set; }
    [StringLength(3)] public string? Currency { get; set; }
}

public class CreateUpdateExclusionInput
{
    [Required, StringLength(32)] public string Code { get; set; } = default!;
    [Required, StringLength(MaakomConsts.MaxNameLength)] public string NameEn { get; set; } = default!;
    [Required, StringLength(MaakomConsts.MaxNameLength)] public string NameAr { get; set; } = default!;
    [StringLength(1000)] public string? DescriptionEn { get; set; }
    [StringLength(1000)] public string? DescriptionAr { get; set; }
    public EmergencyCategory? ExcludedCategory { get; set; }
}

public class NotificationTemplateDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = default!;
    public string TitleEn { get; set; } = default!;
    public string TitleAr { get; set; } = default!;
    public string BodyEn { get; set; } = default!;
    public string BodyAr { get; set; } = default!;
    public string ExternalChannels { get; set; } = default!;
    public string Severity { get; set; } = default!;
    public bool IsActive { get; set; }
}

public class UpdateNotificationTemplateInput
{
    [Required, StringLength(256)] public string TitleEn { get; set; } = default!;
    [Required, StringLength(256)] public string TitleAr { get; set; } = default!;
    [Required, StringLength(2000)] public string BodyEn { get; set; } = default!;
    [Required, StringLength(2000)] public string BodyAr { get; set; } = default!;
    [StringLength(128)] public string ExternalChannels { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

public class TransportProviderDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = default!;
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public TransportProviderType Type { get; set; }
    public string? CountriesServed { get; set; }
    public string? Phone { get; set; }
    public bool IsActive { get; set; }
    public bool IsFictional { get; set; }
}

public class CreateUpdateHospitalInput
{
    [Required, StringLength(32)] public string Code { get; set; } = default!;
    [Required, StringLength(MaakomConsts.MaxNameLength)] public string NameEn { get; set; } = default!;
    [Required, StringLength(MaakomConsts.MaxNameLength)] public string NameAr { get; set; } = default!;
    [Required, StringLength(2, MinimumLength = 2)] public string CountryCode { get; set; } = default!;
    [Required, StringLength(128)] public string City { get; set; } = default!;
    [StringLength(256)] public string? Address { get; set; }
    [StringLength(MaakomConsts.MaxPhoneLength)] public string? Phone { get; set; }
    [Range(-90, 90)] public double Latitude { get; set; }
    [Range(-180, 180)] public double Longitude { get; set; }
    public bool IsPartner { get; set; }
    public bool AcceptsGop { get; set; }
    public bool HasEmergencyDepartment { get; set; } = true;
    public bool IsReceivingFacilityInKingdom { get; set; }
    [StringLength(512)] public string? Specialties { get; set; }
}

public class ExchangeRateDto
{
    public Guid Id { get; set; }
    public string FromCurrency { get; set; } = default!;
    public string ToCurrency { get; set; } = default!;
    public decimal Rate { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public string Source { get; set; } = default!;
}

public class CreateExchangeRateInput
{
    [Required, StringLength(3, MinimumLength = 3)] public string FromCurrency { get; set; } = default!;
    [Required, StringLength(3, MinimumLength = 3)] public string ToCurrency { get; set; } = default!;
    [Range(0.000001, 1_000_000)] public decimal Rate { get; set; }
    public DateOnly EffectiveDate { get; set; }
    [Required, StringLength(128)] public string Source { get; set; } = default!;
}

// ---- Integration monitoring & simulator ------------------------------------------------------

public class IntegrationEventDto
{
    public Guid Id { get; set; }
    public string Provider { get; set; } = default!;
    public IntegrationDirection Direction { get; set; }
    public string Operation { get; set; } = default!;
    public IntegrationEventStatus Status { get; set; }
    public string? IdempotencyKey { get; set; }
    public string? ExternalReference { get; set; }
    public Guid? CaseId { get; set; }
    public string? CaseReference { get; set; }
    public int Attempts { get; set; }
    public int? HttpStatus { get; set; }
    public long? ElapsedMilliseconds { get; set; }
    public string? PayloadSummary { get; set; }
    public string? Error { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? CorrelationId { get; set; }
}

public class OutboxMessageDto
{
    public Guid Id { get; set; }
    public string EventType { get; set; } = default!;
    public DateTime OccurredAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
    public DateTime NextAttemptAt { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
    public bool DeadLettered { get; set; }
    public Guid? CaseId { get; set; }
}

public class NotificationDeliveryDto
{
    public Guid Id { get; set; }
    public NotificationChannel Channel { get; set; }
    public string RecipientMasked { get; set; } = default!;
    public string Language { get; set; } = default!;
    public string? Subject { get; set; }
    public string Body { get; set; } = default!;
    public string TemplateCode { get; set; } = default!;
    public Guid? CaseId { get; set; }
    public DeliveryStatus Status { get; set; }
    public string? Provider { get; set; }
    public string? ExternalMessageId { get; set; }
    public int Attempts { get; set; }
    public DateTime CreationTime { get; set; }
    public DateTime? SentAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public string? LastError { get; set; }
}

public class BorderEventDto
{
    public Guid Id { get; set; }
    public string ExternalEventId { get; set; } = default!;
    public string NationalIdMasked { get; set; } = default!;
    public string? CitizenName { get; set; }
    public string Direction { get; set; } = default!;
    public DateTime OccurredAt { get; set; }
    public DateTime ReceivedAt { get; set; }
    public string CountryCode { get; set; } = default!;
    public string? PortOfEntry { get; set; }
    public string? TravelReference { get; set; }
    public string Status { get; set; } = default!;
    public string? ProcessingNotes { get; set; }
}

public class SimulateBorderEventInput
{
    [Required] public Guid CitizenId { get; set; }
    /// <summary>Departure | Arrival</summary>
    [Required] public string Direction { get; set; } = "Departure";
    [Required, StringLength(2, MinimumLength = 2)] public string CountryCode { get; set; } = "FR";
    /// <summary>Optional explicit time (to simulate delayed events). Defaults to now.</summary>
    public DateTime? OccurredAt { get; set; }
    [StringLength(64)] public string? PortOfEntry { get; set; }
    [StringLength(64)] public string? TravelReference { get; set; }
    /// <summary>Re-send a previous event id to test deduplication.</summary>
    [StringLength(128)] public string? ReuseEventId { get; set; }
    /// <summary>Number of times the external system delivers the same event (duplicate delivery test).</summary>
    [Range(1, 5)] public int DeliveryCount { get; set; } = 1;
}

public class SimulatorCitizenDto
{
    public Guid Id { get; set; }
    public string FullNameEn { get; set; } = default!;
    public string FullNameAr { get; set; } = default!;
    public string NationalIdMasked { get; set; } = default!;
    public string? UserName { get; set; }
    public string CoverageStatus { get; set; } = default!;
    public string? CurrentCountry { get; set; }
    public int ActiveCases { get; set; }
}

public class ProviderBehaviorDto
{
    public string Provider { get; set; } = default!;
    public string Code { get; set; } = default!;
    public SimulatedBehavior Behavior { get; set; }
    public int DelaySeconds { get; set; }
    /// <summary>For insurers: automatically acknowledge (and optionally accept) referrals after the delay.</summary>
    public string AutoRespond { get; set; } = "none";
}

public class SimulateInsurerResponseInput
{
    [Required] public Guid CaseId { get; set; }
    /// <summary>acknowledge | accept | reject | issue-gop | reject-gop</summary>
    [Required] public string Action { get; set; } = "acknowledge";
    [StringLength(MaakomConsts.MaxReasonLength)] public string? Reason { get; set; }
    public decimal? Amount { get; set; }
    [StringLength(3)] public string? Currency { get; set; }
}

public class SimulateHospitalResponseInput
{
    [Required] public Guid CaseId { get; set; }
    /// <summary>accept | decline | admit | discharge</summary>
    [Required] public string Action { get; set; } = "accept";
    [StringLength(MaakomConsts.MaxReasonLength)] public string? Reason { get; set; }
}

public class SimulateEvacuationUpdateInput
{
    [Required] public Guid CaseId { get; set; }
    public EvacuationMilestone Milestone { get; set; }
    [StringLength(MaakomConsts.MaxReasonLength)] public string? Note { get; set; }
}

public class SimulateCrashInput
{
    [Required] public Guid CitizenId { get; set; }
    [Range(-90, 90)] public double? Latitude { get; set; }
    [Range(-180, 180)] public double? Longitude { get; set; }
    [StringLength(2)] public string? CountryCode { get; set; }
}

public class SimulatorStatusDto
{
    public bool DemoMode { get; set; }
    public bool MockServicesReachable { get; set; }
    public string? MockServicesError { get; set; }
    public int SlaAccelerationFactor { get; set; }
    public int PendingOutbox { get; set; }
    public int DeadLetteredOutbox { get; set; }
    public int PendingDeliveries { get; set; }
    public List<ProviderBehaviorDto> Behaviors { get; set; } = new();
}

public class HealthComponentDto
{
    public string Name { get; set; } = default!;
    public string Status { get; set; } = default!;
    public string? Detail { get; set; }
    public double? DurationMs { get; set; }
}

public class SystemHealthDto
{
    public string Status { get; set; } = default!;
    public string Version { get; set; } = default!;
    public bool DemoMode { get; set; }
    public DateTime CheckedAt { get; set; }
    public List<HealthComponentDto> Components { get; set; } = new();
}
