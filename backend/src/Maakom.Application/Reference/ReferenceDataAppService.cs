using Maakom.Admin;
using Maakom.Cases;
using Maakom.Citizens;
using Maakom.Content;
using Maakom.Embassies;
using Maakom.Hospitals;
using Maakom.Insurance;
using Maakom.Organizations;
using Microsoft.AspNetCore.Authorization;
using NetTopologySuite.Geometries;
using Volo.Abp.Domain.Repositories;

namespace Maakom.Reference;

/// <summary>Read-only reference data: countries &amp; emergency numbers, embassies, hospitals (PostGIS nearest search), awareness/FAQ content.</summary>
[Authorize]
public class ReferenceDataAppService : MaakomAppService
{
    private readonly IRepository<Country, string> _countries;
    private readonly IRepository<Embassy, Guid> _embassies;
    private readonly IRepository<Jurisdiction, Guid> _jurisdictions;
    private readonly IRepository<Hospital, Guid> _hospitals;
    private readonly IRepository<ContentArticle, Guid> _content;
    private readonly IRepository<InsuranceCompany, Guid> _insurers;
    private readonly IRepository<Organization, Guid> _organizations;

    public ReferenceDataAppService(IRepository<Country, string> countries, IRepository<Embassy, Guid> embassies, IRepository<Jurisdiction, Guid> jurisdictions,
        IRepository<Hospital, Guid> hospitals, IRepository<ContentArticle, Guid> content, IRepository<InsuranceCompany, Guid> insurers,
        IRepository<Organization, Guid> organizations)
    {
        _countries = countries;
        _embassies = embassies;
        _jurisdictions = jurisdictions;
        _hospitals = hospitals;
        _content = content;
        _insurers = insurers;
        _organizations = organizations;
    }

    [AllowAnonymous]
    public async Task<List<CountryDto>> GetCountriesAsync() =>
        (await _countries.GetListAsync()).OrderBy(c => c.NameEn).Select(c => new CountryDto
        {
            Code = c.Id, NameEn = c.NameEn, NameAr = c.NameAr, TimeZone = c.TimeZone, EmergencyNumber = c.EmergencyNumber,
            AmbulanceNumber = c.AmbulanceNumber, PoliceNumber = c.PoliceNumber, DefaultCurrency = c.DefaultCurrency,
            Latitude = c.Latitude, Longitude = c.Longitude, TravelAdvisoryEn = c.TravelAdvisoryEn, TravelAdvisoryAr = c.TravelAdvisoryAr
        }).ToList();

    [AllowAnonymous]
    public async Task<List<EmbassyDto>> GetEmbassiesAsync(string? countryCode = null)
    {
        var list = await _embassies.GetListAsync();
        var jurisdictions = await _jurisdictions.GetListAsync();
        if (!string.IsNullOrWhiteSpace(countryCode))
        {
            var cc = countryCode.ToUpperInvariant();
            var orgs = jurisdictions.Where(j => j.CountryCode == cc).Select(j => j.OrganizationId).ToHashSet();
            list = list.Where(e => e.CountryCode == cc || orgs.Contains(e.OrganizationId)).ToList();
        }
        return list.OrderBy(e => e.CountryCode).ThenBy(e => e.IsConsulate).Select(e => new EmbassyDto
        {
            Id = e.Id, OrganizationId = e.OrganizationId, NameEn = e.NameEn, NameAr = e.NameAr, CountryCode = e.CountryCode, City = e.City,
            Address = e.Address, Phone = e.Phone, EmergencyPhone = e.EmergencyPhone, Email = e.Email, WorkingHours = e.WorkingHours,
            Latitude = e.Latitude, Longitude = e.Longitude, IsConsulate = e.IsConsulate, IsFictionalContact = e.IsFictionalContact,
            Jurisdiction = jurisdictions.Where(j => j.OrganizationId == e.OrganizationId).Select(j => j.CountryCode).OrderBy(x => x).ToList()
        }).ToList();
    }

    /// <summary>Nearest hospitals using PostGIS geography distance (seeded, fictional hospitals).</summary>
    public async Task<List<HospitalDto>> GetNearbyHospitalsAsync(NearbyHospitalsInput input)
    {
        var origin = new Point(input.Longitude, input.Latitude) { SRID = 4326 };
        var radius = input.RadiusKm * 1000;
        var q = await _hospitals.GetQueryableAsync();
        var rows = await AsyncExecuter.ToListAsync(q
            .Where(h => h.Location.IsWithinDistance(origin, radius))
            .OrderBy(h => h.Location.Distance(origin))
            .Select(h => new { Hospital = h, Distance = h.Location.Distance(origin) })
            .Take(input.Max));
        return rows.Select(r => CaseViewBuilder.MapHospital(r.Hospital, Math.Round(r.Distance / 1000, 1))).ToList();
    }

    public async Task<List<HospitalDto>> GetHospitalsAsync(string? countryCode = null, bool? receivingInKingdom = null)
    {
        var q = await _hospitals.GetQueryableAsync();
        if (!string.IsNullOrWhiteSpace(countryCode)) q = q.Where(h => h.CountryCode == countryCode.ToUpper());
        if (receivingInKingdom == true) q = q.Where(h => h.IsReceivingFacilityInKingdom);
        return (await AsyncExecuter.ToListAsync(q.OrderBy(h => h.CountryCode).ThenBy(h => h.NameEn))).Select(h => CaseViewBuilder.MapHospital(h)).ToList();
    }

    [AllowAnonymous]
    public async Task<List<ContentArticleDto>> GetContentAsync(ContentType? type = null)
    {
        var list = await _content.GetListAsync(c => c.IsPublished && (type == null || c.Type == type));
        return list.OrderBy(c => c.Type).ThenBy(c => c.SortOrder).Select(c => new ContentArticleDto
        {
            Id = c.Id, Type = c.Type, TitleEn = c.TitleEn, TitleAr = c.TitleAr, BodyEn = c.BodyEn, BodyAr = c.BodyAr, Icon = c.Icon, SortOrder = c.SortOrder
        }).ToList();
    }

    public async Task<List<InsuranceCompanyDto>> GetInsurersAsync() =>
        (await _insurers.GetListAsync()).OrderBy(i => i.Code).Select(AdminMapping.MapInsurer).ToList();

    public async Task<List<OrganizationDto>> GetAssistanceProvidersAsync() =>
        (await _organizations.GetListAsync(o => o.Type == OrganizationType.AssistanceProvider && o.IsActive)).OrderBy(o => o.NameEn)
        .Select(o => new OrganizationDto { Id = o.Id, Code = o.Code, NameEn = o.NameEn, NameAr = o.NameAr, Type = o.Type, CountryCode = o.CountryCode, IsActive = o.IsActive, IsFictional = o.IsFictional })
        .ToList();
}
