using Maakom.Cases;
using Maakom.Permissions;
using Maakom.Reporting;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Domain.Repositories;

namespace Maakom.Embassies;

/// <summary>Embassy & consular workspace: jurisdiction-scoped dashboard and consular assistance records.</summary>
[Authorize(MaakomPermissions.Embassy.Default)]
public class EmbassyAppService : MaakomAppService
{
    private readonly IRepository<ConsularAssistanceRecord, Guid> _records;

    public EmbassyAppService(IRepository<ConsularAssistanceRecord, Guid> records) => _records = records;

    [Authorize(MaakomPermissions.Dashboards.Embassy)]
    public async Task<EmbassyDashboardDto> GetDashboardAsync()
    {
        var actor = await GetActorAsync();
        if (!actor.IsEmbassy) Forbid();
        var q = AccessPolicy.Filter(await CaseRepository.GetQueryableAsync(), actor);
        var list = await AsyncExecuter.ToListAsync(q);
        var active = list.Where(c => c.IsActive).ToList();
        var org = ActorProvider.Organization!;
        return new EmbassyDashboardDto
        {
            EmbassyNameEn = org.NameEn,
            EmbassyNameAr = org.NameAr,
            Jurisdiction = actor.JurisdictionCountries.OrderBy(x => x).ToList(),
            ActiveCases = active.Count,
            CriticalCases = active.Count(c => c.Priority == CasePriority.Critical),
            CreatedByEmbassy = list.Count(c => c.ReportedByOrganizationId == actor.OrganizationId),
            UnidentifiedPatients = active.Count(c => c.IsUnidentified),
            ActiveEvacuations = list.Count(c => CaseStateMachines.IsEvacuationActive(c.EvacuationStatus))
        };
    }

    [Authorize(MaakomPermissions.Embassy.RecordAssistance)]
    public async Task<ConsularAssistanceDto> RecordAssistanceAsync(Guid id, ConsularAssistanceInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Embassy.RecordAssistance);
        if (!actor.IsEmbassy) Forbid();
        var record = new ConsularAssistanceRecord(GuidGenerator.Create(), c.Id, actor.OrganizationId!.Value, input.AssistanceType, input.Details,
            input.PerformedAt?.ToUniversalTime() ?? Clock.Now) { OfficerName = actor.Name };
        await _records.InsertAsync(record);
        if (c.EmbassyOrganizationId is null) c.SetEmbassy(actor.OrganizationId);
        await Workflow.AddTimelineAsync(c, TimelineCatalog.ConsularAssistance, input.ShareWithCitizen ? CaseVisibility.Citizen : CaseVisibility.Partner, actor,
            $"{input.AssistanceType}: {input.Details}");
        await Audit.LogAsync(actor, "Embassy.AssistanceRecorded", nameof(ConsularAssistanceRecord), record.Id, c.Id, $"type={input.AssistanceType}");
        await Workflow.SaveAsync(c, "ConsularAssistance", CaseVisibility.Partner);
        return new ConsularAssistanceDto { Id = record.Id, AssistanceType = record.AssistanceType, Details = record.Details, PerformedAt = record.PerformedAt, OfficerName = record.OfficerName };
    }
}
