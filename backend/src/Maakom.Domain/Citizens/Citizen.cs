using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Entities.Auditing;

namespace Maakom.Citizens;

/// <summary>A Saudi citizen beneficiary. All demonstration records are synthetic.</summary>
public class Citizen : FullAuditedAggregateRoot<Guid>
{
    public Guid? UserId { get; set; }
    /// <summary>Synthetic 10-digit national identifier. Never written to ordinary application logs.</summary>
    public string NationalId { get; set; } = default!;
    public string FullNameEn { get; set; } = default!;
    public string FullNameAr { get; set; } = default!;
    public DateOnly DateOfBirth { get; set; }
    public Gender Gender { get; set; }
    public string? PhoneNumber { get; set; }
    public string? Email { get; set; }
    public string? PassportNumber { get; set; }
    public string? BloodType { get; set; }
    /// <summary>Sensitive medical information; exposed only to authorised clinical and operations roles.</summary>
    public string? MedicalNotes { get; set; }
    public string PreferredLanguage { get; set; } = "ar";
    public LocationSharingPreference LocationSharing { get; set; } = LocationSharingPreference.OnEmergencyOnly;
    public DateTime? LocationSharingUpdatedAt { get; set; }
    public bool CrashDetectionConsent { get; set; }
    public DateTime? CrashDetectionConsentAt { get; set; }
    public bool IdentityVerified { get; set; }
    public DateTime? IdentityVerifiedAt { get; set; }
    public string? IdentityVerificationProvider { get; set; }
    public bool IsSynthetic { get; set; } = true;

    protected Citizen() { }

    public Citizen(Guid id, string nationalId, string fullNameEn, string fullNameAr, DateOnly dateOfBirth, Gender gender) : base(id)
    {
        NationalId = nationalId;
        FullNameEn = fullNameEn;
        FullNameAr = fullNameAr;
        DateOfBirth = dateOfBirth;
        Gender = gender;
    }

    public void SetLocationSharing(LocationSharingPreference preference, DateTime at)
    {
        LocationSharing = preference;
        LocationSharingUpdatedAt = at;
    }

    public void SetCrashDetectionConsent(bool consent, DateTime at)
    {
        CrashDetectionConsent = consent;
        CrashDetectionConsentAt = at;
    }

    public void MarkIdentityVerified(string provider, DateTime at)
    {
        IdentityVerified = true;
        IdentityVerifiedAt = at;
        IdentityVerificationProvider = provider;
    }
}

public class Dependent : FullAuditedEntity<Guid>
{
    public Guid CitizenId { get; set; }
    public string FullNameEn { get; set; } = default!;
    public string FullNameAr { get; set; } = default!;
    public FamilyRelationship Relationship { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? NationalId { get; set; }
    /// <summary>If the family member also has a MA'AKOM account, their citizen profile.</summary>
    public Guid? LinkedCitizenId { get; set; }
    /// <summary>Explicit permission granted by the primary citizen for this family member to follow their emergency cases.</summary>
    public bool CanFollowCases { get; set; }

    protected Dependent() { }

    public Dependent(Guid id, Guid citizenId, string nameEn, string nameAr, FamilyRelationship relationship) : base(id)
    {
        CitizenId = citizenId;
        FullNameEn = nameEn;
        FullNameAr = nameAr;
        Relationship = relationship;
    }
}

public class EmergencyContact : FullAuditedEntity<Guid>
{
    public Guid CitizenId { get; set; }
    public string Name { get; set; } = default!;
    public string Relationship { get; set; } = default!;
    public string PhoneNumber { get; set; } = default!;
    public bool IsPrimary { get; set; }

    protected EmergencyContact() { }

    public EmergencyContact(Guid id, Guid citizenId, string name, string relationship, string phone, bool isPrimary) : base(id)
    {
        CitizenId = citizenId;
        Name = name;
        Relationship = relationship;
        PhoneNumber = phone;
        IsPrimary = isPrimary;
    }
}

/// <summary>A registered device and its reported capabilities (push, crash detection).</summary>
public class CitizenDevice : Entity<Guid>
{
    public Guid CitizenId { get; set; }
    public string DeviceId { get; set; } = default!;
    public DevicePlatform Platform { get; set; }
    public string? PushToken { get; set; }
    public string? AppVersion { get; set; }
    public bool CrashDetectionSupported { get; set; }
    public string? CrashDetectionMechanism { get; set; }
    public DateTime RegisteredAt { get; set; }
    public DateTime LastSeenAt { get; set; }

    protected CitizenDevice() { }

    public CitizenDevice(Guid id, Guid citizenId, string deviceId, DevicePlatform platform, DateTime at) : base(id)
    {
        CitizenId = citizenId;
        DeviceId = deviceId;
        Platform = platform;
        RegisteredAt = at;
        LastSeenAt = at;
    }
}
