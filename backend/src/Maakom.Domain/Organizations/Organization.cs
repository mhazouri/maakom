using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Entities.Auditing;

namespace Maakom.Organizations;

/// <summary>Any organisation participating in the platform (operations centre, insurer, assistance provider, embassy, ...).</summary>
public class Organization : FullAuditedAggregateRoot<Guid>
{
    public string Code { get; set; } = default!;
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public OrganizationType Type { get; set; }
    public string? CountryCode { get; set; }
    public string? City { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    /// <summary>All seeded organisations are fictional and must be presented as such.</summary>
    public bool IsFictional { get; set; } = true;
    public bool IsActive { get; set; } = true;

    protected Organization() { }

    public Organization(Guid id, string code, string nameEn, string nameAr, OrganizationType type) : base(id)
    {
        Code = code;
        NameEn = nameEn;
        NameAr = nameAr;
        Type = type;
    }
}

/// <summary>Countries an organisation (typically an embassy or consulate) is authorised to act for.</summary>
public class Jurisdiction : Entity<Guid>
{
    public Guid OrganizationId { get; set; }
    public string CountryCode { get; set; } = default!;

    protected Jurisdiction() { }

    public Jurisdiction(Guid id, Guid organizationId, string countryCode) : base(id)
    {
        OrganizationId = organizationId;
        CountryCode = countryCode;
    }
}

/// <summary>Links a platform user to the organisation they act for. Drives organisation-level data isolation.</summary>
public class OrganizationMember : CreationAuditedEntity<Guid>
{
    public Guid UserId { get; set; }
    public Guid OrganizationId { get; set; }
    public string? JobTitle { get; set; }
    /// <summary>Professional licence number for clinical reviewers (demo values are synthetic).</summary>
    public string? ProfessionalLicense { get; set; }

    protected OrganizationMember() { }

    public OrganizationMember(Guid id, Guid userId, Guid organizationId, string? jobTitle = null) : base(id)
    {
        UserId = userId;
        OrganizationId = organizationId;
        JobTitle = jobTitle;
    }
}
