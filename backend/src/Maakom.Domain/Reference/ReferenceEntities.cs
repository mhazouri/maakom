using Maakom.Content;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Entities.Auditing;

namespace Maakom.Reference;

/// <summary>Country reference data including local emergency numbers and operational time zone.</summary>
public class Country : Entity<string>
{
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

    protected Country() { }

    public Country(string code, string nameEn, string nameAr, string timeZone, string emergencyNumber, string currency, double lat, double lng) : base(code)
    {
        NameEn = nameEn;
        NameAr = nameAr;
        TimeZone = timeZone;
        EmergencyNumber = emergencyNumber;
        DefaultCurrency = currency;
        Latitude = lat;
        Longitude = lng;
    }
}

/// <summary>Explicitly configured exchange rate, recorded so financial totals across currencies are traceable.</summary>
public class ExchangeRate : FullAuditedEntity<Guid>
{
    public string FromCurrency { get; set; } = default!;
    public string ToCurrency { get; set; } = default!;
    public decimal Rate { get; set; }
    public DateOnly EffectiveDate { get; set; }
    public string Source { get; set; } = default!;

    protected ExchangeRate() { }

    public ExchangeRate(Guid id, string from, string to, decimal rate, DateOnly effectiveDate, string source) : base(id)
    {
        FromCurrency = from;
        ToCurrency = to;
        Rate = rate;
        EffectiveDate = effectiveDate;
        Source = source;
    }
}

/// <summary>Awareness and FAQ content shown in the citizen application.</summary>
public class ContentArticle : FullAuditedAggregateRoot<Guid>
{
    public ContentType Type { get; set; }
    public string TitleEn { get; set; } = default!;
    public string TitleAr { get; set; } = default!;
    public string BodyEn { get; set; } = default!;
    public string BodyAr { get; set; } = default!;
    public string? Icon { get; set; }
    public int SortOrder { get; set; }
    public bool IsPublished { get; set; } = true;

    protected ContentArticle() { }

    public ContentArticle(Guid id, ContentType type, string titleEn, string titleAr, string bodyEn, string bodyAr, int sortOrder) : base(id)
    {
        Type = type;
        TitleEn = titleEn;
        TitleAr = titleAr;
        BodyEn = bodyEn;
        BodyAr = bodyAr;
        SortOrder = sortOrder;
    }
}
