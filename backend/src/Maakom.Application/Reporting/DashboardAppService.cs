using Volo.Abp.Settings;
using Maakom.Cases;
using Maakom.Evacuation;
using Maakom.Exceptional;
using Maakom.Gop;
using Maakom.Hospitals;
using Maakom.Insurance;
using Maakom.Permissions;
using Maakom.Reference;
using Maakom.Security;
using Maakom.Settings;
using Maakom.Sla;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Domain.Repositories;

namespace Maakom.Reporting;

/// <summary>
/// Operations, insurance and governance dashboards. Every figure is computed from persisted records at request time.
/// Financial totals are grouped by currency; a combined figure is shown only with an explicitly configured exchange rate.
/// </summary>
[Authorize]
public class DashboardAppService : MaakomAppService
{
    private readonly IRepository<SlaInstance, Guid> _sla;
    private readonly IRepository<SlaPolicy, Guid> _slaPolicies;
    private readonly IRepository<Escalation, Guid> _escalations;
    private readonly IRepository<GuaranteeOfPayment, Guid> _gops;
    private readonly IRepository<InsuranceCompany, Guid> _insurers;
    private readonly IRepository<Country, string> _countries;
    private readonly IRepository<HospitalAdmission, Guid> _admissions;
    private readonly IRepository<Hospital, Guid> _hospitals;
    private readonly IRepository<ExceptionalCoverageRequest, Guid> _exceptional;
    private readonly IRepository<MedicalEvacuation, Guid> _evacuations;
    private readonly IRepository<ExchangeRate, Guid> _rates;
    private readonly CaseViewBuilder _views;

    public DashboardAppService(IRepository<SlaInstance, Guid> sla, IRepository<SlaPolicy, Guid> slaPolicies, IRepository<Escalation, Guid> escalations,
        IRepository<GuaranteeOfPayment, Guid> gops, IRepository<InsuranceCompany, Guid> insurers, IRepository<Country, string> countries,
        IRepository<HospitalAdmission, Guid> admissions, IRepository<Hospital, Guid> hospitals, IRepository<ExceptionalCoverageRequest, Guid> exceptional,
        IRepository<MedicalEvacuation, Guid> evacuations, IRepository<ExchangeRate, Guid> rates, CaseViewBuilder views)
    {
        _sla = sla;
        _slaPolicies = slaPolicies;
        _escalations = escalations;
        _gops = gops;
        _insurers = insurers;
        _countries = countries;
        _admissions = admissions;
        _hospitals = hospitals;
        _exceptional = exceptional;
        _evacuations = evacuations;
        _rates = rates;
        _views = views;
    }

    internal async Task<List<EmergencyCase>> FilteredCasesAsync(DashboardFilterInput f, ActorScope actor)
    {
        var q = AccessPolicy.Filter(await CaseRepository.GetQueryableAsync(), actor);
        if (f.From.HasValue) q = q.Where(c => c.ReportedAt >= f.From.Value.ToUniversalTime());
        if (f.To.HasValue) q = q.Where(c => c.ReportedAt <= f.To.Value.ToUniversalTime());
        if (!string.IsNullOrWhiteSpace(f.CountryCode)) q = q.Where(c => c.CountryCode == f.CountryCode.ToUpper());
        if (f.InsuranceCompanyId.HasValue) q = q.Where(c => c.InsuranceCompanyId == f.InsuranceCompanyId);
        if (f.Priority.HasValue) q = q.Where(c => c.Priority == f.Priority);
        if (f.Status.HasValue) q = q.Where(c => c.Status == f.Status);
        return await AsyncExecuter.ToListAsync(q);
    }

    [Authorize(MaakomPermissions.Dashboards.Operations)]
    public async Task<OperationsDashboardDto> GetOperationsAsync(DashboardFilterInput input)
    {
        var actor = await GetActorAsync();
        var cases = await FilteredCasesAsync(input, actor);
        var ids = cases.Select(c => c.Id).ToHashSet();
        var active = cases.Where(c => c.IsActive).ToList();
        var breaches = (await _sla.GetListAsync(s => s.Status == SlaInstanceStatus.Breached)).Where(s => ids.Contains(s.CaseId)).ToList();
        var openEscalations = (await _escalations.GetListAsync(e => e.Status != EscalationStatus.Resolved)).Count(e => ids.Contains(e.CaseId));
        var countries = (await _countries.GetListAsync()).ToDictionary(c => c.Id);
        var insurers = (await _insurers.GetListAsync()).ToDictionary(i => i.Id);

        var ack = cases.Where(c => c.AcknowledgedAt.HasValue).Select(c => (c.AcknowledgedAt!.Value - c.ReportedAt).TotalSeconds).ToList();
        var contact = cases.Where(c => c.FirstCitizenContactAt.HasValue).Select(c => (c.FirstCitizenContactAt!.Value - c.ReportedAt).TotalSeconds).ToList();

        var mapCases = active.Where(c => c.Latitude.HasValue).OrderByDescending(c => c.Priority).Take(200).ToList();
        return new OperationsDashboardDto
        {
            NewSosRequests = cases.Count(c => c.Status == EmergencyCaseStatus.New),
            ActiveCases = active.Count,
            CriticalCases = active.Count(c => c.Priority == CasePriority.Critical),
            PendingAssignment = active.Count(c => c.AssignedOfficerId == null),
            AwaitingInsuranceResponse = active.Count(c => c.ReferralStatus is InsuranceReferralStatus.Referred or InsuranceReferralStatus.Acknowledged),
            AwaitingGop = active.Count(c => c.GopStatus is GopStatus.Requested or GopStatus.UnderReview or GopStatus.Approved),
            ActiveEvacuations = cases.Count(c => CaseStateMachines.IsEvacuationActive(c.EvacuationStatus)),
            SlaBreaches = breaches.Count,
            OpenEscalations = openEscalations,
            ResolvedCases = cases.Count(c => c.Status is EmergencyCaseStatus.Resolved or EmergencyCaseStatus.Closed),
            AverageAcknowledgementSeconds = ack.Count == 0 ? null : Math.Round(ack.Average(), 1),
            AverageFirstContactSeconds = contact.Count == 0 ? null : Math.Round(contact.Average(), 1),
            ByCountry = cases.GroupBy(c => c.CountryCode).Select(g => new KeyValueDto
            {
                Key = g.Key, LabelEn = countries.GetValueOrDefault(g.Key)?.NameEn ?? g.Key, LabelAr = countries.GetValueOrDefault(g.Key)?.NameAr ?? g.Key, Value = g.Count()
            }).OrderByDescending(k => k.Value).ToList(),
            ByInsurer = cases.Where(c => c.InsuranceCompanyId.HasValue).GroupBy(c => c.InsuranceCompanyId!.Value).Select(g => new KeyValueDto
            {
                Key = g.Key.ToString(), LabelEn = insurers.GetValueOrDefault(g.Key)?.NameEn, LabelAr = insurers.GetValueOrDefault(g.Key)?.NameAr, Value = g.Count()
            }).OrderByDescending(k => k.Value).ToList(),
            ByCategory = cases.GroupBy(c => c.Category).Select(g => new KeyValueDto { Key = g.Key.ToString(), LabelEn = g.Key.ToString(), Value = g.Count() }).OrderByDescending(k => k.Value).ToList(),
            ByPriority = cases.GroupBy(c => c.Priority).Select(g => new KeyValueDto { Key = g.Key.ToString(), LabelEn = g.Key.ToString(), Value = g.Count() }).ToList(),
            ByStatus = cases.GroupBy(c => c.Status).Select(g => new KeyValueDto { Key = g.Key.ToString(), LabelEn = g.Key.ToString(), Value = g.Count() }).ToList(),
            Trend = Trend(cases, breaches, input.From, input.To),
            MapCases = await _views.BuildSummariesAsync(mapCases),
            GeneratedAt = Clock.Now
        };
    }

    [Authorize(MaakomPermissions.Dashboards.Insurance)]
    public async Task<InsuranceDashboardDto> GetInsuranceAsync()
    {
        var actor = await GetActorAsync();
        if (!(actor.IsInsurer || actor.IsAssistanceProvider)) Forbid();
        var cases = await AsyncExecuter.ToListAsync(AccessPolicy.Filter(await CaseRepository.GetQueryableAsync(), actor));
        var ids = cases.Select(c => c.Id).ToHashSet();
        var gops = actor.IsInsurer ? await _gops.GetListAsync(g => g.InsuranceCompanyId == actor.InsuranceCompanyId) : new List<GuaranteeOfPayment>();
        var breaches = (await _sla.GetListAsync(s => s.Status == SlaInstanceStatus.Breached && s.Action == SlaAction.InsuranceAcknowledgement)).Count(s => ids.Contains(s.CaseId));
        var org = ActorProvider.Organization;
        return new InsuranceDashboardDto
        {
            InsurerNameEn = org?.NameEn ?? "",
            InsurerNameAr = org?.NameAr ?? "",
            AwaitingAcknowledgement = cases.Count(c => c.IsActive && c.ReferralStatus == InsuranceReferralStatus.Referred),
            AwaitingDecision = cases.Count(c => c.IsActive && c.ReferralStatus == InsuranceReferralStatus.Acknowledged),
            Accepted = cases.Count(c => c.ReferralStatus == InsuranceReferralStatus.Accepted),
            GopPending = gops.Count(g => g.Status is GopStatus.Requested or GopStatus.UnderReview or GopStatus.Approved),
            GopIssued = gops.Count(g => g.Status == GopStatus.Issued),
            ActiveEvacuations = cases.Count(c => CaseStateMachines.IsEvacuationActive(c.EvacuationStatus)),
            SlaBreaches = breaches,
            GopIssuedByCurrency = gops.Where(g => g.Status == GopStatus.Issued && g.ApprovedAmount.HasValue).GroupBy(g => g.Currency)
                .Select(g => new CurrencyAmountDto { Currency = g.Key, Amount = g.Sum(x => x.ApprovedAmount!.Value), Count = g.Count() }).ToList(),
            ByCountry = cases.GroupBy(c => c.CountryCode).Select(g => new KeyValueDto { Key = g.Key, LabelEn = g.Key, Value = g.Count() }).ToList()
        };
    }

    [Authorize(MaakomPermissions.Governance.Default)]
    public async Task<GovernanceDashboardDto> GetGovernanceAsync(DashboardFilterInput input)
    {
        var actor = await GetActorAsync();
        var cases = await FilteredCasesAsync(input, actor);
        var ids = cases.Select(c => c.Id).ToHashSet();
        var countries = (await _countries.GetListAsync()).ToDictionary(c => c.Id);
        var insurers = (await _insurers.GetListAsync()).ToDictionary(i => i.Id);
        var slaAll = (await _sla.GetListAsync()).Where(s => ids.Contains(s.CaseId)).ToList();
        var policies = await _slaPolicies.GetListAsync();
        var gops = (await _gops.GetListAsync()).Where(g => ids.Contains(g.CaseId)).ToList();
        var exceptional = (await _exceptional.GetListAsync()).Where(x => ids.Contains(x.CaseId)).ToList();
        var admissions = (await _admissions.GetListAsync()).Where(a => ids.Contains(a.CaseId)).ToList();
        var hospitals = (await _hospitals.GetListAsync()).ToDictionary(h => h.Id);
        var evacs = (await _evacuations.GetListAsync()).Where(e => ids.Contains(e.CaseId)).ToList();

        var closedSla = slaAll.Where(s => s.Status is SlaInstanceStatus.Met or SlaInstanceStatus.Breached).ToList();
        var compliance = closedSla.Count == 0 ? 100 : Math.Round(100.0 * closedSla.Count(s => s.Status == SlaInstanceStatus.Met) / closedSla.Count, 1);
        var ack = cases.Where(c => c.AcknowledgedAt.HasValue).Select(c => (c.AcknowledgedAt!.Value - c.ReportedAt).TotalSeconds).ToList();
        var resolution = cases.Where(c => c.ResolvedAt.HasValue).Select(c => (c.ResolvedAt!.Value - c.ReportedAt).TotalHours).ToList();

        var issued = gops.Where(g => g.Status == GopStatus.Issued && g.ApprovedAmount.HasValue).GroupBy(g => g.Currency)
            .Select(g => new CurrencyAmountDto { Currency = g.Key, Amount = g.Sum(x => x.ApprovedAmount!.Value), Count = g.Count() }).OrderBy(x => x.Currency).ToList();
        var pending = gops.Where(g => g.Status is GopStatus.Requested or GopStatus.UnderReview or GopStatus.Approved).GroupBy(g => g.Currency)
            .Select(g => new CurrencyAmountDto { Currency = g.Key, Amount = g.Sum(x => x.ApprovedAmount ?? x.RequestedAmount ?? 0), Count = g.Count() }).OrderBy(x => x.Currency).ToList();

        // Optional combined exposure: only when every currency has an explicitly configured rate to the reporting currency.
        var reporting = await SettingProvider.GetOrNullAsync(MaakomSettingNames.ReportingCurrency) ?? "SAR";
        var rates = await _rates.GetListAsync(r => r.ToCurrency == reporting);
        decimal? exposure = 0;
        var notes = new List<string>();
        foreach (var cur in issued)
        {
            if (cur.Currency == reporting) { exposure += cur.Amount; continue; }
            var rate = rates.Where(r => r.FromCurrency == cur.Currency).OrderByDescending(r => r.EffectiveDate).FirstOrDefault();
            if (rate is null) { exposure = null; notes.Add($"No configured {cur.Currency}→{reporting} rate"); break; }
            exposure += cur.Amount * rate.Rate;
            notes.Add($"{cur.Currency}→{reporting} {rate.Rate} ({rate.Source}, {rate.EffectiveDate:yyyy-MM-dd})");
        }

        return new GovernanceDashboardDto
        {
            TotalCases = cases.Count,
            ActiveCases = cases.Count(c => c.IsActive),
            ResolvedOrClosed = cases.Count(c => c.Status is EmergencyCaseStatus.Resolved or EmergencyCaseStatus.Closed),
            CriticalCases = cases.Count(c => c.Priority == CasePriority.Critical),
            Evacuations = evacs.Count,
            EvacuationsCompleted = evacs.Count(e => e.Status == EvacuationStatus.Completed),
            EvacuationsActive = evacs.Count(e => e.IsActive),
            ExceptionalPending = exceptional.Count(x => x.IsPending),
            ExceptionalApproved = exceptional.Count(x => x.Status == ExceptionalRequestStatus.Approved),
            ExceptionalRejected = exceptional.Count(x => x.Status == ExceptionalRequestStatus.Rejected),
            SlaCompliancePercent = compliance,
            SlaBreaches = slaAll.Count(s => s.Status == SlaInstanceStatus.Breached),
            AverageAcknowledgementSeconds = ack.Count == 0 ? null : Math.Round(ack.Average(), 1),
            AverageResolutionHours = resolution.Count == 0 ? null : Math.Round(resolution.Average(), 1),
            GopIssuedByCurrency = issued,
            GopPendingByCurrency = pending,
            FinancialExposureInReportingCurrency = issued.Count == 0 ? 0 : exposure,
            ReportingCurrency = reporting,
            ExchangeRateNote = notes.Count == 0 ? null : string.Join("; ", notes),
            ByCountry = cases.GroupBy(c => c.CountryCode).Select(g => new KeyValueDto
            {
                Key = g.Key, LabelEn = countries.GetValueOrDefault(g.Key)?.NameEn ?? g.Key, LabelAr = countries.GetValueOrDefault(g.Key)?.NameAr ?? g.Key, Value = g.Count()
            }).OrderByDescending(k => k.Value).ToList(),
            ByInsurer = cases.Where(c => c.InsuranceCompanyId.HasValue).GroupBy(c => c.InsuranceCompanyId!.Value).Select(g => new KeyValueDto
            {
                Key = g.Key.ToString(), LabelEn = insurers.GetValueOrDefault(g.Key)?.NameEn, LabelAr = insurers.GetValueOrDefault(g.Key)?.NameAr, Value = g.Count()
            }).ToList(),
            ByCategory = cases.GroupBy(c => c.Category).Select(g => new KeyValueDto { Key = g.Key.ToString(), LabelEn = g.Key.ToString(), Value = g.Count() }).OrderByDescending(k => k.Value).ToList(),
            ByStatus = cases.GroupBy(c => c.Status).Select(g => new KeyValueDto { Key = g.Key.ToString(), LabelEn = g.Key.ToString(), Value = g.Count() }).ToList(),
            InsurerPerformance = insurers.Values.OrderBy(i => i.Code).Select(i =>
            {
                var referred = cases.Where(c => c.InsuranceCompanyId == i.Id && c.ReferralStatus != InsuranceReferralStatus.NotReferred).ToList();
                var ackTimes = referred.Where(c => c.ReferredAt.HasValue && c.InsurerAcknowledgedAt.HasValue)
                    .Select(c => (c.InsurerAcknowledgedAt!.Value - c.ReferredAt!.Value).TotalMinutes).ToList();
                var refIds = referred.Select(c => c.Id).ToHashSet();
                return new InsurerPerformanceDto
                {
                    InsuranceCompanyId = i.Id,
                    NameEn = i.NameEn,
                    NameAr = i.NameAr,
                    Referred = referred.Count,
                    Accepted = referred.Count(c => c.ReferralStatus == InsuranceReferralStatus.Accepted),
                    Rejected = referred.Count(c => c.ReferralStatus == InsuranceReferralStatus.Rejected),
                    Pending = referred.Count(c => c.ReferralStatus is InsuranceReferralStatus.Referred or InsuranceReferralStatus.Acknowledged),
                    AverageAcknowledgementMinutes = ackTimes.Count == 0 ? null : Math.Round(ackTimes.Average(), 1),
                    AcknowledgementSlaBreaches = slaAll.Count(s => s.Action == SlaAction.InsuranceAcknowledgement && s.Status == SlaInstanceStatus.Breached && refIds.Contains(s.CaseId)),
                    GopsIssued = gops.Count(g => g.InsuranceCompanyId == i.Id && g.Status == GopStatus.Issued)
                };
            }).ToList(),
            HospitalResponse = admissions.GroupBy(a => a.HospitalId).Select(g =>
            {
                var h = hospitals.GetValueOrDefault(g.Key);
                var responded = g.Where(a => a.RespondedAt.HasValue && a.RequestedAt.HasValue).Select(a => (a.RespondedAt!.Value - a.RequestedAt!.Value).TotalMinutes).ToList();
                return new HospitalResponseDto
                {
                    HospitalNameEn = h?.NameEn ?? "?",
                    CountryCode = h?.CountryCode ?? "",
                    Requests = g.Count(),
                    Accepted = g.Count(a => a.Status is Hospitals.HospitalAdmissionStatus.Accepted or Hospitals.HospitalAdmissionStatus.Admitted or Hospitals.HospitalAdmissionStatus.Discharged),
                    Declined = g.Count(a => a.Status == Hospitals.HospitalAdmissionStatus.Declined),
                    AverageResponseMinutes = responded.Count == 0 ? null : Math.Round(responded.Average(), 1)
                };
            }).OrderByDescending(h => h.Requests).ToList(),
            SlaCompliance = policies.OrderBy(p => p.Action).Select(p =>
            {
                var inst = slaAll.Where(s => s.PolicyId == p.Id).ToList();
                var met = inst.Count(s => s.Status == SlaInstanceStatus.Met);
                var breached = inst.Count(s => s.Status == SlaInstanceStatus.Breached);
                var elapsed = inst.Where(s => s.ElapsedSeconds.HasValue).Select(s => s.ElapsedSeconds!.Value).ToList();
                return new SlaComplianceDto
                {
                    PolicyCode = p.Code, NameEn = p.NameEn, NameAr = p.NameAr, TargetSeconds = p.TargetSeconds, Met = met, Breached = breached,
                    Open = inst.Count(s => s.IsOpen),
                    CompliancePercent = met + breached == 0 ? 100 : Math.Round(100.0 * met / (met + breached), 1),
                    AverageElapsedSeconds = elapsed.Count == 0 ? null : Math.Round(elapsed.Average(), 1)
                };
            }).ToList(),
            Trend = Trend(cases, slaAll.Where(s => s.Status == SlaInstanceStatus.Breached).ToList(), input.From, input.To),
            GeneratedAt = Clock.Now
        };
    }

    private List<TrendPointDto> Trend(List<EmergencyCase> cases, List<SlaInstance> breaches, DateTime? from, DateTime? to)
    {
        var end = DateOnly.FromDateTime(to ?? Clock.Now);
        var start = DateOnly.FromDateTime(from ?? Clock.Now.AddDays(-29));
        if (end.DayNumber - start.DayNumber > 180) start = end.AddDays(-180);
        var points = new List<TrendPointDto>();
        for (var d = start; d <= end; d = d.AddDays(1))
        {
            points.Add(new TrendPointDto
            {
                Date = d,
                NewCases = cases.Count(c => DateOnly.FromDateTime(c.ReportedAt) == d),
                Resolved = cases.Count(c => c.ResolvedAt.HasValue && DateOnly.FromDateTime(c.ResolvedAt.Value) == d),
                SlaBreaches = breaches.Count(s => s.BreachedAt.HasValue && DateOnly.FromDateTime(s.BreachedAt.Value) == d)
            });
        }
        return points;
    }
}
