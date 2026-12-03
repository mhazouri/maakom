using System.Globalization;
using System.Text;
using Maakom.Audit;
using Maakom.Cases;
using Maakom.Documents;
using Maakom.Exceptional;
using Maakom.Gop;
using Maakom.Insurance;
using Maakom.Permissions;
using Maakom.Sla;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Content;
using Volo.Abp.Domain.Repositories;

namespace Maakom.Reporting;

/// <summary>Governance &amp; Insurance Authority: escalations, audit trail and downloadable CSV/PDF reports built from persisted records.</summary>
[Authorize(MaakomPermissions.Governance.Default)]
public class GovernanceAppService : MaakomAppService
{
    private readonly DashboardAppService _dashboards;
    private readonly IRepository<SlaInstance, Guid> _sla;
    private readonly IRepository<Escalation, Guid> _escalations;
    private readonly IRepository<GuaranteeOfPayment, Guid> _gops;
    private readonly IRepository<ExceptionalCoverageRequest, Guid> _exceptional;
    private readonly IRepository<AuditTrailEntry, Guid> _audit;
    private readonly IRepository<InsuranceCompany, Guid> _insurers;

    public GovernanceAppService(DashboardAppService dashboards, IRepository<SlaInstance, Guid> sla, IRepository<Escalation, Guid> escalations,
        IRepository<GuaranteeOfPayment, Guid> gops, IRepository<ExceptionalCoverageRequest, Guid> exceptional, IRepository<AuditTrailEntry, Guid> audit,
        IRepository<InsuranceCompany, Guid> insurers)
    {
        _dashboards = dashboards;
        _sla = sla;
        _escalations = escalations;
        _gops = gops;
        _exceptional = exceptional;
        _audit = audit;
        _insurers = insurers;
    }

    public async Task<PagedResultDto<EscalationDto>> GetEscalationsAsync(PagedResultRequestDto input, bool openOnly = false)
    {
        var q = await _escalations.GetQueryableAsync();
        if (openOnly) q = q.Where(e => e.Status != EscalationStatus.Resolved);
        var total = await AsyncExecuter.CountAsync(q);
        var list = await AsyncExecuter.ToListAsync(q.OrderByDescending(e => e.RaisedAt).Skip(input.SkipCount).Take(input.MaxResultCount));
        var caseIds = list.Select(e => e.CaseId).ToList();
        var refs = (await CaseRepository.GetListAsync(c => caseIds.Contains(c.Id))).ToDictionary(c => c.Id, c => c.ReferenceNumber);
        return new PagedResultDto<EscalationDto>(total, list.Select(e => CaseViewBuilder.MapEscalation(e, refs.GetValueOrDefault(e.CaseId))).ToList());
    }

    [Authorize(MaakomPermissions.Governance.Audit)]
    public async Task<PagedResultDto<AuditEntryDto>> GetAuditTrailAsync(PagedResultRequestDto input, string? action = null, Guid? caseId = null, DateTime? from = null, DateTime? to = null)
    {
        var q = await _audit.GetQueryableAsync();
        if (!string.IsNullOrWhiteSpace(action)) q = q.Where(a => a.Action.Contains(action));
        if (caseId.HasValue) q = q.Where(a => a.CaseId == caseId);
        if (from.HasValue) q = q.Where(a => a.OccurredAt >= from.Value.ToUniversalTime());
        if (to.HasValue) q = q.Where(a => a.OccurredAt <= to.Value.ToUniversalTime());
        var total = await AsyncExecuter.CountAsync(q);
        var list = await AsyncExecuter.ToListAsync(q.OrderByDescending(a => a.OccurredAt).Skip(input.SkipCount).Take(Math.Min(input.MaxResultCount, 500)));
        return new PagedResultDto<AuditEntryDto>(total, list.Select(CaseAppService.MapAudit).ToList());
    }

    /// <summary>CSV report. type = cases | sla | gop | exceptional | audit</summary>
    [Authorize(MaakomPermissions.Governance.Reports)]
    public async Task<IRemoteStreamContent> GetCsvReportAsync(string type, DashboardFilterInput input)
    {
        var actor = await GetActorAsync();
        var cases = await _dashboards.FilteredCasesAsync(input, actor);
        var ids = cases.Select(c => c.Id).ToHashSet();
        var insurers = (await _insurers.GetListAsync()).ToDictionary(i => i.Id, i => i.NameEn);
        var sb = new StringBuilder();
        switch (type.ToLowerInvariant())
        {
            case "sla":
                sb.AppendLine("CaseReference,Policy,Action,Iteration,StartedAtUtc,DueAtUtc,Status,MetAtUtc,BreachedAtUtc,ElapsedSeconds,AccelerationFactor");
                var refs = cases.ToDictionary(c => c.Id, c => c.ReferenceNumber);
                foreach (var s in (await _sla.GetListAsync()).Where(s => ids.Contains(s.CaseId)).OrderBy(s => s.StartedAt))
                    sb.AppendLine(Csv(refs[s.CaseId], s.PolicyCode, s.Action, s.Iteration, s.StartedAt, s.DueAt, s.Status, s.MetAt, s.BreachedAt, s.ElapsedSeconds, s.AccelerationFactor));
                break;
            case "gop":
                sb.AppendLine("GopReference,CaseReference,Insurer,Status,RequestedAmount,ApprovedAmount,Currency,IssueDateUtc,ValidUntilUtc,Demonstration");
                foreach (var g in (await _gops.GetListAsync()).Where(g => ids.Contains(g.CaseId)).OrderBy(g => g.RequestedAt))
                    sb.AppendLine(Csv(g.Reference, g.CaseReference, insurers.GetValueOrDefault(g.InsuranceCompanyId), g.Status, g.RequestedAmount, g.ApprovedAmount, g.Currency, g.IssueDate, g.ValidUntil, g.IsDemonstration));
                break;
            case "exceptional":
                sb.AppendLine("Reference,CaseReference,Status,Reason,EstimatedAmount,ApprovedAmount,Currency,RequestedBy,SubmittedAtUtc,Reviewer,DecidedAtUtc,DecisionReason,AuthorisationRef");
                foreach (var x in (await _exceptional.GetListAsync()).Where(x => ids.Contains(x.CaseId)).OrderBy(x => x.SubmittedAt))
                    sb.AppendLine(Csv(x.Reference, x.CaseReference, x.Status, x.Reason, x.EstimatedAmount, x.ApprovedAmount, x.Currency, x.RequestedByName, x.SubmittedAt, x.ReviewerName, x.DecidedAt, x.DecisionReason, x.FinancialAuthorizationReference));
                break;
            case "audit":
                await AuthorizationService.CheckAsync(MaakomPermissions.Governance.Audit);
                sb.AppendLine("OccurredAtUtc,Actor,Roles,Action,EntityType,EntityId,CaseId,Details,Reason,Succeeded,CorrelationId");
                foreach (var a in (await _audit.GetListAsync()).OrderByDescending(a => a.OccurredAt).Take(5000))
                    sb.AppendLine(Csv(a.OccurredAt, a.ActorName, a.ActorRoles, a.Action, a.EntityType, a.EntityId, a.CaseId, a.Details, a.Reason, a.Succeeded, a.CorrelationId));
                break;
            default:
                sb.AppendLine("Reference,ReportedAtUtc,Country,Category,Priority,Status,Coverage,Referral,Insurer,Gop,Treatment,Evacuation,AcknowledgedAtUtc,ResolvedAtUtc,Source");
                foreach (var c in cases.OrderBy(c => c.ReportedAt))
                    sb.AppendLine(Csv(c.ReferenceNumber, c.ReportedAt, c.CountryCode, c.Category, c.Priority, c.Status, c.CoverageStatus, c.ReferralStatus,
                        c.InsuranceCompanyId.HasValue ? insurers.GetValueOrDefault(c.InsuranceCompanyId.Value) : null, c.GopStatus, c.TreatmentStatus, c.EvacuationStatus,
                        c.AcknowledgedAt, c.ResolvedAt, c.Source));
                break;
        }
        await Audit.LogAsync(actor, "Report.Downloaded", "Report", type, details: $"format=csv; rows={sb.ToString().Count(ch => ch == '\n') - 1}");
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return new RemoteStreamContent(new MemoryStream(bytes), $"maakom-{type}-report-{Clock.Now:yyyyMMdd-HHmm}.csv", "text/csv");
    }

    /// <summary>Executive PDF summary built from the governance dashboard figures.</summary>
    [Authorize(MaakomPermissions.Governance.Reports)]
    public async Task<IRemoteStreamContent> GetPdfReportAsync(DashboardFilterInput input)
    {
        var actor = await GetActorAsync();
        var d = await _dashboards.GetGovernanceAsync(input);
        var brand = Options.GetBrand();
        using var pdf = new PdfWriter(brand, $"{brand.NameEn} Governance Report (DEMO)", "DEMONSTRATION DATA",
            $"Synthetic demonstration data. Figures are computed from the {brand.NameEn} evaluation database and do not represent real operations.");
        pdf.Title("Governance & Insurance Authority Report");
        pdf.Paragraph($"Generated {d.GeneratedAt:yyyy-MM-dd HH:mm} UTC by {actor.Name}. Period: {input.From?.ToString("yyyy-MM-dd") ?? "all"} – {input.To?.ToString("yyyy-MM-dd") ?? "now"}" +
                      (input.CountryCode is null ? "" : $"; country {input.CountryCode}") + (input.Priority is null ? "" : $"; priority {input.Priority}"));
        pdf.Heading("Emergency cases");
        pdf.Field("Total cases", d.TotalCases.ToString());
        pdf.Field("Active / resolved or closed", $"{d.ActiveCases} / {d.ResolvedOrClosed}");
        pdf.Field("Critical cases", d.CriticalCases.ToString());
        pdf.Field("Avg. acknowledgement", d.AverageAcknowledgementSeconds is null ? "—" : $"{d.AverageAcknowledgementSeconds:N0} s");
        pdf.Field("Avg. time to resolution", d.AverageResolutionHours is null ? "—" : $"{d.AverageResolutionHours:N1} h");
        pdf.Heading("Service levels (demonstration targets)");
        pdf.Field("Overall compliance", $"{d.SlaCompliancePercent:N1} %  ({d.SlaBreaches} breaches)");
        pdf.Row(["Policy", "Target (s)", "Met", "Breached", "Open", "Compliance"], [200, 70, 50, 60, 50, 70], header: true);
        foreach (var s in d.SlaCompliance) pdf.Row([s.NameEn, s.TargetSeconds.ToString(), s.Met.ToString(), s.Breached.ToString(), s.Open.ToString(), $"{s.CompliancePercent:N1}%"], [200, 70, 50, 60, 50, 70]);
        pdf.Heading("Guarantees of payment (by currency – not combined)");
        foreach (var g in d.GopIssuedByCurrency) pdf.Field($"Issued ({g.Currency})", $"{g.Amount:N2} {g.Currency} in {g.Count} GOP(s)");
        foreach (var g in d.GopPendingByCurrency) pdf.Field($"Pending ({g.Currency})", $"{g.Amount:N2} {g.Currency} in {g.Count} request(s)");
        pdf.Field($"Exposure in {d.ReportingCurrency}", d.FinancialExposureInReportingCurrency is null ? "Not computed – missing configured exchange rate" : $"{d.FinancialExposureInReportingCurrency:N2} {d.ReportingCurrency}");
        if (d.ExchangeRateNote is not null) pdf.Paragraph($"Rates used: {d.ExchangeRateNote}", 8);
        pdf.Heading("Insurer performance (fictional insurers)");
        pdf.Row(["Insurer", "Referred", "Accepted", "Rejected", "Pending", "Avg ack (min)", "GOPs"], [170, 55, 55, 55, 50, 70, 45], header: true);
        foreach (var i in d.InsurerPerformance) pdf.Row([i.NameEn, i.Referred.ToString(), i.Accepted.ToString(), i.Rejected.ToString(), i.Pending.ToString(), i.AverageAcknowledgementMinutes?.ToString("N1") ?? "—", i.GopsIssued.ToString()], [170, 55, 55, 55, 50, 70, 45]);
        pdf.Heading("Medical evacuation & exceptional coverage");
        pdf.Field("Evacuations (active / completed)", $"{d.Evacuations} ({d.EvacuationsActive} / {d.EvacuationsCompleted})");
        pdf.Field("Exceptional requests", $"pending {d.ExceptionalPending}, approved {d.ExceptionalApproved}, rejected {d.ExceptionalRejected}");
        pdf.Heading("Cases by country");
        foreach (var c in d.ByCountry) pdf.Field(c.LabelEn ?? c.Key, c.Value.ToString(CultureInfo.InvariantCulture));
        await Audit.LogAsync(actor, "Report.Downloaded", "Report", "governance", details: "format=pdf");
        return new RemoteStreamContent(new MemoryStream(pdf.ToBytes()), $"maakom-governance-report-{Clock.Now:yyyyMMdd-HHmm}.pdf", "application/pdf");
    }

    private static string Csv(params object?[] values) => string.Join(",", values.Select(v =>
    {
        var s = v switch
        {
            null => "",
            DateTime dt => dt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            decimal m => m.ToString(CultureInfo.InvariantCulture),
            double dbl => dbl.ToString("0.##", CultureInfo.InvariantCulture),
            _ => v.ToString() ?? ""
        };
        // CSV-injection protection: neutralise leading formula characters.
        if (s.Length > 0 && "=+-@\t\r".Contains(s[0])) s = "'" + s;
        return s.Contains(',') || s.Contains('"') || s.Contains('\n') ? $"\"{s.Replace("\"", "\"\"")}\"" : s;
    }));
}
