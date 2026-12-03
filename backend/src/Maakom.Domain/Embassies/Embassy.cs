using Volo.Abp.Domain.Entities.Auditing;

namespace Maakom.Embassies;

/// <summary>
/// Embassy / consulate directory entry. Linked to an organisation whose <c>Jurisdiction</c> rows define which countries its officers may act for.
/// Contact details in the demonstration are fictional placeholders and must not be used to reach real missions.
/// </summary>
public class Embassy : FullAuditedAggregateRoot<Guid>
{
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
    public bool IsFictionalContact { get; set; } = true;

    protected Embassy() { }

    public Embassy(Guid id, Guid organizationId, string nameEn, string nameAr, string countryCode, string city) : base(id)
    {
        OrganizationId = organizationId;
        NameEn = nameEn;
        NameAr = nameAr;
        CountryCode = countryCode;
        City = city;
    }
}
