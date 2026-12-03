using Maakom.Citizens;
using Maakom.Insurance;

namespace Maakom.Admin;

public static class AdminMapping
{
    public static PolicyDto MapPolicy(InsurancePolicy p) => new()
    {
        Id = p.Id,
        Code = p.Code,
        NameEn = p.NameEn,
        NameAr = p.NameAr,
        DescriptionEn = p.DescriptionEn,
        DescriptionAr = p.DescriptionAr,
        Status = p.Status,
        OverallLimit = p.OverallLimit,
        Currency = p.Currency,
        MaxTripDays = p.MaxTripDays,
        TerminationRule = p.TerminationRule,
        ReturnGraceHours = p.ReturnGraceHours,
        MinimumAgeYears = p.MinimumAgeYears,
        IsDemonstration = p.IsDemonstration,
        Benefits = p.Benefits.OrderBy(b => b.SortOrder).Select(b => new BenefitDto
        {
            Id = b.Id, Code = b.Code, NameEn = b.NameEn, NameAr = b.NameAr, DescriptionEn = b.DescriptionEn, DescriptionAr = b.DescriptionAr,
            LimitAmount = b.LimitAmount, Currency = b.Currency
        }).ToList(),
        Exclusions = p.Exclusions.Select(e => new ExclusionDto
        {
            Id = e.Id, Code = e.Code, NameEn = e.NameEn, NameAr = e.NameAr, DescriptionEn = e.DescriptionEn, DescriptionAr = e.DescriptionAr,
            ExcludedCategory = e.ExcludedCategory
        }).ToList()
    };

    public static InsuranceCompanyDto MapInsurer(InsuranceCompany i) => new()
    {
        Id = i.Id, OrganizationId = i.OrganizationId, Code = i.Code, NameEn = i.NameEn, NameAr = i.NameAr, LicenseNumber = i.LicenseNumber,
        IsActive = i.IsActive, PoolShare = i.PoolShare, OperationsPhone = i.OperationsPhone, OperationsEmail = i.OperationsEmail, IsFictional = i.IsFictional
    };
}
