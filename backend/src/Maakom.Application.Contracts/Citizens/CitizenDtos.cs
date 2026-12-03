using System.ComponentModel.DataAnnotations;
using Maakom.Cases;
using Maakom.Content;
using Maakom.Insurance;
using Maakom.Travel;

namespace Maakom.Citizens;

public class MeDto
{
    public Guid UserId { get; set; }
    public string UserName { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string? Email { get; set; }
    public List<string> Roles { get; set; } = new();
    public List<string> GrantedPermissions { get; set; } = new();
    public Guid? OrganizationId { get; set; }
    public string? OrganizationNameEn { get; set; }
    public string? OrganizationNameAr { get; set; }
    public string? OrganizationType { get; set; }
    public Guid? InsuranceCompanyId { get; set; }
    public List<string> JurisdictionCountries { get; set; } = new();
    public Guid? CitizenId { get; set; }
    public string PrimaryWorkspace { get; set; } = "operations";
    public bool DemoMode { get; set; }
    public string DemoBanner { get; set; } = MaakomConsts.DemoBanner;
}

public class CitizenProfileDto
{
    public Guid Id { get; set; }
    public string NationalIdMasked { get; set; } = default!;
    public string FullNameEn { get; set; } = default!;
    public string FullNameAr { get; set; } = default!;
    public DateOnly DateOfBirth { get; set; }
    public Gender Gender { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Email { get; set; }
    public string? PassportNumber { get; set; }
    public string? BloodType { get; set; }
    public string? MedicalNotes { get; set; }
    public string PreferredLanguage { get; set; } = "ar";
    public LocationSharingPreference LocationSharing { get; set; }
    public DateTime? LocationSharingUpdatedAt { get; set; }
    public bool CrashDetectionConsent { get; set; }
    public bool IdentityVerified { get; set; }
    public string? IdentityVerificationProvider { get; set; }
    public bool IsSynthetic { get; set; }
    public TravelRecordDto? CurrentTrip { get; set; }
    public List<DependentDto> Dependents { get; set; } = new();
    public List<EmergencyContactDto> EmergencyContacts { get; set; } = new();
    /// <summary>Citizens who authorised this user to follow their emergency cases.</summary>
    public List<FollowedCitizenDto> FollowedCitizens { get; set; } = new();
}

public class FollowedCitizenDto
{
    public Guid CitizenId { get; set; }
    public string FullNameEn { get; set; } = default!;
    public string FullNameAr { get; set; } = default!;
    public string Relationship { get; set; } = default!;
}

public class UpdateProfileInput
{
    [StringLength(MaakomConsts.MaxPhoneLength)] public string? PhoneNumber { get; set; }
    [EmailAddress, StringLength(256)] public string? Email { get; set; }
    [RegularExpression("^(ar|en)$")] public string PreferredLanguage { get; set; } = "ar";
    [StringLength(3)] public string? BloodType { get; set; }
    [StringLength(1000)] public string? MedicalNotes { get; set; }
}

public class DependentDto
{
    public Guid Id { get; set; }
    public string FullNameEn { get; set; } = default!;
    public string FullNameAr { get; set; } = default!;
    public FamilyRelationship Relationship { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public bool CanFollowCases { get; set; }
    public bool HasAccount { get; set; }
}

public class CreateUpdateDependentInput
{
    [Required, StringLength(MaakomConsts.MaxNameLength)] public string FullNameEn { get; set; } = default!;
    [Required, StringLength(MaakomConsts.MaxNameLength)] public string FullNameAr { get; set; } = default!;
    public FamilyRelationship Relationship { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    [StringLength(10, MinimumLength = 10)] public string? NationalId { get; set; }
    /// <summary>Explicit permission for this family member (if they have a MA'AKOM account) to follow your emergency cases.</summary>
    public bool CanFollowCases { get; set; }
}

public class CreateUpdateEmergencyContactInput
{
    [Required, StringLength(MaakomConsts.MaxNameLength)] public string Name { get; set; } = default!;
    [Required, StringLength(64)] public string Relationship { get; set; } = default!;
    [Required, StringLength(MaakomConsts.MaxPhoneLength)] public string PhoneNumber { get; set; } = default!;
    public bool IsPrimary { get; set; }
}

public class LocationPreferenceInput
{
    public LocationSharingPreference Preference { get; set; }
}

public class CrashConsentInput
{
    public bool Consent { get; set; }
}

public class RegisterDeviceInput
{
    [Required, StringLength(128, MinimumLength = 6)] public string DeviceId { get; set; } = default!;
    public DevicePlatform Platform { get; set; }
    [StringLength(512)] public string? PushToken { get; set; }
    [StringLength(32)] public string? AppVersion { get; set; }
}

public class DeviceCapabilityDto
{
    public string Platform { get; set; } = default!;
    public bool CrashDetectionSupported { get; set; }
    public bool RequiresEntitlement { get; set; }
    public string Mechanism { get; set; } = default!;
    public string Limitations { get; set; } = default!;
}

public class InsuranceCardDto
{
    public string Status { get; set; } = "Inactive";   // Active | Inactive | PendingVerification
    public string CitizenNameEn { get; set; } = default!;
    public string CitizenNameAr { get; set; } = default!;
    public string NationalIdMasked { get; set; } = default!;
    public string? CertificateNumber { get; set; }
    public string? PolicyCode { get; set; }
    public string? PolicyNameEn { get; set; }
    public string? PolicyNameAr { get; set; }
    public string? InsurerNameEn { get; set; }
    public string? InsurerNameAr { get; set; }
    public string? InsurerPhone { get; set; }
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public string? DestinationCountryCode { get; set; }
    public string? DestinationNameEn { get; set; }
    public string? DestinationNameAr { get; set; }
    public string? StatusReason { get; set; }
    public decimal? OverallLimit { get; set; }
    public string? Currency { get; set; }
    public string Disclaimer { get; set; } = "Demonstration coverage only – not an approved national insurance policy.";
    public string DisclaimerAr { get; set; } = "تغطية تجريبية فقط – ليست وثيقة تأمين وطنية معتمدة.";
}

public class PolicyDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = default!;
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public string? DescriptionEn { get; set; }
    public string? DescriptionAr { get; set; }
    public InsurancePolicyStatus Status { get; set; }
    public decimal OverallLimit { get; set; }
    public string Currency { get; set; } = default!;
    public int MaxTripDays { get; set; }
    public CoverageTerminationRule TerminationRule { get; set; }
    public int ReturnGraceHours { get; set; }
    public int MinimumAgeYears { get; set; }
    public bool IsDemonstration { get; set; }
    public List<BenefitDto> Benefits { get; set; } = new();
    public List<ExclusionDto> Exclusions { get; set; } = new();
}

public class BenefitDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = default!;
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public string? DescriptionEn { get; set; }
    public string? DescriptionAr { get; set; }
    public decimal? LimitAmount { get; set; }
    public string? Currency { get; set; }
}

public class ExclusionDto
{
    public Guid Id { get; set; }
    public string Code { get; set; } = default!;
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public string? DescriptionEn { get; set; }
    public string? DescriptionAr { get; set; }
    public EmergencyCategory? ExcludedCategory { get; set; }
}

public class TravelRecordDto
{
    public Guid Id { get; set; }
    public string DestinationCountryCode { get; set; } = default!;
    public string? DestinationNameEn { get; set; }
    public string? DestinationNameAr { get; set; }
    public string? DestinationCity { get; set; }
    public DateTime DepartedAt { get; set; }
    public DateTime? ReturnedAt { get; set; }
    public DateTime? PlannedReturnDate { get; set; }
    public TravelRecordStatus Status { get; set; }
    public TravelRecordSource Source { get; set; }
    public string? TravelReference { get; set; }
}

public class RegisterTravelInput
{
    [Required, StringLength(2, MinimumLength = 2)] public string DestinationCountryCode { get; set; } = default!;
    [StringLength(128)] public string? DestinationCity { get; set; }
    public DateTime DepartureDate { get; set; }
    public DateTime? PlannedReturnDate { get; set; }
    [StringLength(500)] public string? Notes { get; set; }
}

public class CountryDto
{
    public string Code { get; set; } = default!;
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public string TimeZone { get; set; } = default!;
    public string EmergencyNumber { get; set; } = default!;
    public string? AmbulanceNumber { get; set; }
    public string? PoliceNumber { get; set; }
    public string DefaultCurrency { get; set; } = default!;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string? TravelAdvisoryEn { get; set; }
    public string? TravelAdvisoryAr { get; set; }
}

public class EmbassyDto
{
    public Guid Id { get; set; }
    public Guid OrganizationId { get; set; }
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public string CountryCode { get; set; } = default!;
    public string City { get; set; } = default!;
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? EmergencyPhone { get; set; }
    public string? Email { get; set; }
    public string? WorkingHours { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public bool IsConsulate { get; set; }
    public bool IsFictionalContact { get; set; }
    public List<string> Jurisdiction { get; set; } = new();
}

public class ContentArticleDto
{
    public Guid Id { get; set; }
    public ContentType Type { get; set; }
    public string TitleEn { get; set; } = default!;
    public string TitleAr { get; set; } = default!;
    public string BodyEn { get; set; } = default!;
    public string BodyAr { get; set; } = default!;
    public string? Icon { get; set; }
    public int SortOrder { get; set; }
}

public class NearbyHospitalsInput
{
    [Range(-90, 90)] public double Latitude { get; set; }
    [Range(-180, 180)] public double Longitude { get; set; }
    [Range(1, 2000)] public double RadiusKm { get; set; } = 50;
    [Range(1, 50)] public int Max { get; set; } = 10;
}

public class NotificationDto
{
    public Guid Id { get; set; }
    public string TemplateCode { get; set; } = default!;
    public string TitleEn { get; set; } = default!;
    public string TitleAr { get; set; } = default!;
    public string BodyEn { get; set; } = default!;
    public string BodyAr { get; set; } = default!;
    public Guid? CaseId { get; set; }
    public string? CaseReference { get; set; }
    public string? Link { get; set; }
    public string Severity { get; set; } = "info";
    public bool IsRead { get; set; }
    public DateTime CreationTime { get; set; }
}

public class NotificationListDto
{
    public long TotalCount { get; set; }
    public int UnreadCount { get; set; }
    public List<NotificationDto> Items { get; set; } = new();
}

public class CrashEventDto
{
    public Guid Id { get; set; }
    public Guid CitizenId { get; set; }
    public string Status { get; set; } = default!;
    public DateTime DetectedAt { get; set; }
    public DateTime ConfirmationDeadline { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string? CountryCode { get; set; }
    public Guid? CaseId { get; set; }
    public string? CaseReference { get; set; }
    public bool IsSimulated { get; set; }
}

public class ConfirmCrashInput
{
    [StringLength(MaakomConsts.MaxDescriptionLength)] public string? Description { get; set; }
    [Range(-90, 90)] public double? Latitude { get; set; }
    [Range(-180, 180)] public double? Longitude { get; set; }
}

public class SosResultDto
{
    public Guid CaseId { get; set; }
    public string ReferenceNumber { get; set; } = default!;
    public bool WasDuplicateSubmission { get; set; }
    public DateTime PersistedAt { get; set; }
    public EmergencyCaseStatus Status { get; set; }
    public string LocalEmergencyNumber { get; set; } = "112";
    public string GuidanceEn { get; set; } = default!;
    public string GuidanceAr { get; set; } = default!;
}
