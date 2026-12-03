using Maakom.Cases;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Entities.Auditing;

namespace Maakom.Insurance;

/// <summary>A (fictional) insurance company participating in the programme. Several may form an insurance pool.</summary>
public class InsuranceCompany : FullAuditedAggregateRoot<Guid>
{
    public Guid OrganizationId { get; set; }
    public string Code { get; set; } = default!;
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public string? LicenseNumber { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>Share (weight) used by the weighted insurance-pool allocation strategy.</summary>
    public int PoolShare { get; set; } = 1;
    public string? OperationsPhone { get; set; }
    public string? OperationsEmail { get; set; }
    public bool IsFictional { get; set; } = true;

    protected InsuranceCompany() { }

    public InsuranceCompany(Guid id, Guid organizationId, string code, string nameEn, string nameAr) : base(id)
    {
        OrganizationId = organizationId;
        Code = code;
        NameEn = nameEn;
        NameAr = nameAr;
    }
}

/// <summary>
/// A configurable demonstration policy. Benefits, exclusions and limits are illustrative only and are not an approved national insurance policy.
/// </summary>
public class InsurancePolicy : FullAuditedAggregateRoot<Guid>
{
    public string Code { get; set; } = default!;
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public string? DescriptionEn { get; set; }
    public string? DescriptionAr { get; set; }
    public InsurancePolicyStatus Status { get; set; }
    public decimal OverallLimit { get; set; }
    public string Currency { get; set; } = "SAR";
    public int MaxTripDays { get; set; } = 90;
    public CoverageTerminationRule TerminationRule { get; set; } = CoverageTerminationRule.OnReturnToKingdom;
    public int ReturnGraceHours { get; set; } = 24;
    public int MinimumAgeYears { get; set; }
    public bool IsDemonstration { get; set; } = true;
    public List<CoverageBenefit> Benefits { get; set; } = new();
    public List<CoverageExclusion> Exclusions { get; set; } = new();

    protected InsurancePolicy() { }

    public InsurancePolicy(Guid id, string code, string nameEn, string nameAr, decimal overallLimit, string currency) : base(id)
    {
        Code = code;
        NameEn = nameEn;
        NameAr = nameAr;
        OverallLimit = overallLimit;
        Currency = currency;
        Status = InsurancePolicyStatus.Active;
    }
}

public class CoverageBenefit : Entity<Guid>
{
    public Guid PolicyId { get; set; }
    public string Code { get; set; } = default!;
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public string? DescriptionEn { get; set; }
    public string? DescriptionAr { get; set; }
    public decimal? LimitAmount { get; set; }
    public string? Currency { get; set; }
    public int SortOrder { get; set; }

    protected CoverageBenefit() { }

    public CoverageBenefit(Guid id, Guid policyId, string code, string nameEn, string nameAr, decimal? limit, string? currency) : base(id)
    {
        PolicyId = policyId;
        Code = code;
        NameEn = nameEn;
        NameAr = nameAr;
        LimitAmount = limit;
        Currency = currency;
    }
}

public class CoverageExclusion : Entity<Guid>
{
    public Guid PolicyId { get; set; }
    public string Code { get; set; } = default!;
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public string? DescriptionEn { get; set; }
    public string? DescriptionAr { get; set; }
    /// <summary>When set, cases in this category are flagged by the eligibility check as falling under the exclusion (subject to human review).</summary>
    public EmergencyCategory? ExcludedCategory { get; set; }

    protected CoverageExclusion() { }

    public CoverageExclusion(Guid id, Guid policyId, string code, string nameEn, string nameAr, EmergencyCategory? category = null) : base(id)
    {
        PolicyId = policyId;
        Code = code;
        NameEn = nameEn;
        NameAr = nameAr;
        ExcludedCategory = category;
    }
}

/// <summary>A citizen's demonstration coverage for one trip. Coverage eligibility is separate from emergency case registration.</summary>
public class CitizenCoverage : FullAuditedAggregateRoot<Guid>
{
    public Guid CitizenId { get; set; }
    public Guid PolicyId { get; set; }
    public Guid? InsuranceCompanyId { get; set; }
    public Guid? TravelRecordId { get; set; }
    public string CertificateNumber { get; set; } = default!;
    public CitizenCoverageStatus Status { get; set; }
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public DateTime? ActivatedAt { get; set; }
    public DateTime? TerminatedAt { get; set; }
    public string? StatusReason { get; set; }
    public string? DestinationCountryCode { get; set; }

    protected CitizenCoverage() { }

    public CitizenCoverage(Guid id, Guid citizenId, Guid policyId, string certificateNumber) : base(id)
    {
        CitizenId = citizenId;
        PolicyId = policyId;
        CertificateNumber = certificateNumber;
        Status = CitizenCoverageStatus.Inactive;
    }

    public void Activate(Guid? insurerId, Guid travelRecordId, string destination, DateTime from, DateTime? to, DateTime at)
    {
        InsuranceCompanyId = insurerId;
        TravelRecordId = travelRecordId;
        DestinationCountryCode = destination;
        ValidFrom = from;
        ValidTo = to;
        ActivatedAt = at;
        Status = insurerId.HasValue ? CitizenCoverageStatus.Active : CitizenCoverageStatus.PendingVerification;
        StatusReason = insurerId.HasValue ? null : "No insurer could be allocated; pending verification by operations.";
    }

    public void Terminate(DateTime effectiveEnd, string reason, DateTime at)
    {
        ValidTo = effectiveEnd;
        TerminatedAt = at;
        Status = CitizenCoverageStatus.Terminated;
        StatusReason = reason;
    }

    public bool IsEffectiveAt(DateTime instant) =>
        Status is CitizenCoverageStatus.Active or CitizenCoverageStatus.Terminated or CitizenCoverageStatus.Expired
        && ValidFrom.HasValue && ValidFrom <= instant && (ValidTo == null || ValidTo >= instant);
}
