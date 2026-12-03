using Maakom.Cases;

namespace Maakom.Reporting;

public class DashboardFilterInput
{
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public string? CountryCode { get; set; }
    public Guid? InsuranceCompanyId { get; set; }
    public CasePriority? Priority { get; set; }
    public EmergencyCaseStatus? Status { get; set; }
}

public class KeyValueDto
{
    public string Key { get; set; } = default!;
    public string? LabelEn { get; set; }
    public string? LabelAr { get; set; }
    public double Value { get; set; }
}

public class CurrencyAmountDto
{
    public string Currency { get; set; } = default!;
    public decimal Amount { get; set; }
    public int Count { get; set; }
}

public class TrendPointDto
{
    public DateOnly Date { get; set; }
    public int NewCases { get; set; }
    public int Resolved { get; set; }
    public int SlaBreaches { get; set; }
}

public class OperationsDashboardDto
{
    public int NewSosRequests { get; set; }
    public int ActiveCases { get; set; }
    public int CriticalCases { get; set; }
    public int PendingAssignment { get; set; }
    public int AwaitingInsuranceResponse { get; set; }
    public int AwaitingGop { get; set; }
    public int ActiveEvacuations { get; set; }
    public int SlaBreaches { get; set; }
    public int OpenEscalations { get; set; }
    public int ResolvedCases { get; set; }
    public double? AverageAcknowledgementSeconds { get; set; }
    public double? AverageFirstContactSeconds { get; set; }
    public List<KeyValueDto> ByCountry { get; set; } = new();
    public List<KeyValueDto> ByInsurer { get; set; } = new();
    public List<KeyValueDto> ByCategory { get; set; } = new();
    public List<KeyValueDto> ByPriority { get; set; } = new();
    public List<KeyValueDto> ByStatus { get; set; } = new();
    public List<TrendPointDto> Trend { get; set; } = new();
    public List<CaseSummaryDto> MapCases { get; set; } = new();
    public DateTime GeneratedAt { get; set; }
}

public class InsurerPerformanceDto
{
    public Guid InsuranceCompanyId { get; set; }
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public int Referred { get; set; }
    public int Accepted { get; set; }
    public int Rejected { get; set; }
    public int Pending { get; set; }
    public double? AverageAcknowledgementMinutes { get; set; }
    public int AcknowledgementSlaBreaches { get; set; }
    public int GopsIssued { get; set; }
}

public class HospitalResponseDto
{
    public string HospitalNameEn { get; set; } = default!;
    public string CountryCode { get; set; } = default!;
    public int Requests { get; set; }
    public int Accepted { get; set; }
    public int Declined { get; set; }
    public double? AverageResponseMinutes { get; set; }
}

public class SlaComplianceDto
{
    public string PolicyCode { get; set; } = default!;
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public int TargetSeconds { get; set; }
    public int Met { get; set; }
    public int Breached { get; set; }
    public int Open { get; set; }
    public double CompliancePercent { get; set; }
    public double? AverageElapsedSeconds { get; set; }
}

public class GovernanceDashboardDto
{
    public int TotalCases { get; set; }
    public int ActiveCases { get; set; }
    public int ResolvedOrClosed { get; set; }
    public int CriticalCases { get; set; }
    public int Evacuations { get; set; }
    public int EvacuationsCompleted { get; set; }
    public int EvacuationsActive { get; set; }
    public int ExceptionalPending { get; set; }
    public int ExceptionalApproved { get; set; }
    public int ExceptionalRejected { get; set; }
    public double SlaCompliancePercent { get; set; }
    public int SlaBreaches { get; set; }
    public double? AverageAcknowledgementSeconds { get; set; }
    public double? AverageResolutionHours { get; set; }
    public List<CurrencyAmountDto> GopIssuedByCurrency { get; set; } = new();
    public List<CurrencyAmountDto> GopPendingByCurrency { get; set; } = new();
    public decimal? FinancialExposureInReportingCurrency { get; set; }
    public string ReportingCurrency { get; set; } = "SAR";
    public string? ExchangeRateNote { get; set; }
    public List<KeyValueDto> ByCountry { get; set; } = new();
    public List<KeyValueDto> ByInsurer { get; set; } = new();
    public List<KeyValueDto> ByCategory { get; set; } = new();
    public List<KeyValueDto> ByStatus { get; set; } = new();
    public List<InsurerPerformanceDto> InsurerPerformance { get; set; } = new();
    public List<HospitalResponseDto> HospitalResponse { get; set; } = new();
    public List<SlaComplianceDto> SlaCompliance { get; set; } = new();
    public List<TrendPointDto> Trend { get; set; } = new();
    public DateTime GeneratedAt { get; set; }
}

public class InsuranceDashboardDto
{
    public string InsurerNameEn { get; set; } = default!;
    public string InsurerNameAr { get; set; } = default!;
    public int AwaitingAcknowledgement { get; set; }
    public int AwaitingDecision { get; set; }
    public int Accepted { get; set; }
    public int GopPending { get; set; }
    public int GopIssued { get; set; }
    public int ActiveEvacuations { get; set; }
    public int SlaBreaches { get; set; }
    public List<CurrencyAmountDto> GopIssuedByCurrency { get; set; } = new();
    public List<KeyValueDto> ByCountry { get; set; } = new();
}

public class EmbassyDashboardDto
{
    public string EmbassyNameEn { get; set; } = default!;
    public string EmbassyNameAr { get; set; } = default!;
    public List<string> Jurisdiction { get; set; } = new();
    public int ActiveCases { get; set; }
    public int CriticalCases { get; set; }
    public int CreatedByEmbassy { get; set; }
    public int UnidentifiedPatients { get; set; }
    public int ActiveEvacuations { get; set; }
}
