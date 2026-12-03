using NetTopologySuite.Geometries;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Entities.Auditing;

namespace Maakom.Hospitals;

/// <summary>Healthcare provider. Seeded hospitals are fictional; locations are stored as PostGIS geography points.</summary>
public class Hospital : FullAuditedAggregateRoot<Guid>
{
    public string Code { get; set; } = default!;
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public string CountryCode { get; set; } = default!;
    public string City { get; set; } = default!;
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    /// <summary>PostGIS geography(Point, 4326) used for nearest-hospital queries.</summary>
    public Point Location { get; set; } = default!;
    public bool IsPartner { get; set; }
    public bool AcceptsGop { get; set; }
    public bool HasEmergencyDepartment { get; set; } = true;
    public bool IsReceivingFacilityInKingdom { get; set; }
    public string? Specialties { get; set; }
    public bool IsFictional { get; set; } = true;

    protected Hospital() { }

    public Hospital(Guid id, string code, string nameEn, string nameAr, string countryCode, string city, double lat, double lng) : base(id)
    {
        Code = code;
        NameEn = nameEn;
        NameAr = nameAr;
        CountryCode = countryCode;
        City = city;
        SetCoordinates(lat, lng);
    }

    public void SetCoordinates(double lat, double lng)
    {
        Latitude = lat;
        Longitude = lng;
        Location = new Point(lng, lat) { SRID = 4326 };
    }
}

/// <summary>Hospital coordination record for a case (proposed, requested, accepted, admitted, discharged).</summary>
public class HospitalAdmission : FullAuditedAggregateRoot<Guid>
{
    public Guid CaseId { get; set; }
    public Guid HospitalId { get; set; }
    public HospitalAdmissionStatus Status { get; set; }
    public DateTime? RequestedAt { get; set; }
    public DateTime? RespondedAt { get; set; }
    public DateTime? AdmittedAt { get; set; }
    public DateTime? DischargedAt { get; set; }
    public string? Ward { get; set; }
    public string? AttendingPhysician { get; set; }
    public string? ExternalReference { get; set; }
    public string? Notes { get; set; }
    public string? DeclineReason { get; set; }

    protected HospitalAdmission() { }

    public HospitalAdmission(Guid id, Guid caseId, Guid hospitalId, DateTime at) : base(id)
    {
        CaseId = caseId;
        HospitalId = hospitalId;
        Status = HospitalAdmissionStatus.Requested;
        RequestedAt = at;
    }
}
