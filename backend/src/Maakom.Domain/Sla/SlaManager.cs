using Maakom.Cases;
using Maakom.Events;
using Maakom.Insurance;
using Maakom.Notifications;
using Maakom.Settings;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.EventBus.Local;
using Volo.Abp.Settings;

namespace Maakom.Sla;

/// <summary>
/// Persistent SLA engine. Clocks are rows in the database, so evaluation is restart-safe and can run on any worker instance.
/// In demonstration mode an acceleration factor shortens targets so escalation can be observed quickly.
/// </summary>
public class SlaManager : DomainService
{
    private readonly IRepository<SlaPolicy, Guid> _policies;
    private readonly IRepository<SlaInstance, Guid> _instances;
    private readonly IRepository<Escalation, Guid> _escalations;
    private readonly IRepository<EmergencyCase, Guid> _cases;
    private readonly IRepository<CaseTimelineEvent, Guid> _timeline;
    private readonly IRepository<InsuranceCompany, Guid> _insurers;
    private readonly NotificationManager _notifications;
    private readonly ISettingProvider _settings;
    private readonly ILocalEventBus _localEvents;

    public SlaManager(
        IRepository<SlaPolicy, Guid> policies,
        IRepository<SlaInstance, Guid> instances,
        IRepository<Escalation, Guid> escalations,
        IRepository<EmergencyCase, Guid> cases,
        IRepository<CaseTimelineEvent, Guid> timeline,
        IRepository<InsuranceCompany, Guid> insurers,
        NotificationManager notifications,
        ISettingProvider settings,
        ILocalEventBus localEvents)
    {
        _policies = policies;
        _instances = instances;
        _escalations = escalations;
        _cases = cases;
        _timeline = timeline;
        _insurers = insurers;
        _notifications = notifications;
        _settings = settings;
        _localEvents = localEvents;
    }

    public async Task<int> GetAccelerationFactorAsync() =>
        Math.Max(1, await _settings.GetAsync<int>(MaakomSettingNames.SlaAccelerationFactor, 1));

    /// <summary>Starts the clocks that begin when an emergency request is persisted.</summary>
    public async Task StartForNewCaseAsync(EmergencyCase c, DateTime persistedAt)
    {
        // Request persistence is measured from the client's submission time (when supplied) to server persistence.
        foreach (var p in await PoliciesForAsync(SlaAction.RequestPersistence, c.Priority))
        {
            var start = c.ClientSubmittedAt is { } submitted && submitted <= persistedAt && persistedAt - submitted < TimeSpan.FromHours(1)
                ? submitted : persistedAt;
            var inst = new SlaInstance(GuidGenerator.Create(), c.Id, p, start, 1);
            inst.Meet(persistedAt);
            if (inst.ElapsedSeconds > p.TargetSeconds)
            {
                inst.Status = SlaInstanceStatus.Breached;
                inst.BreachedAt = persistedAt;
            }
            await _instances.InsertAsync(inst);
        }

        await StartAsync(c, SlaAction.CriticalAcknowledgement, persistedAt);
        await StartAsync(c, SlaAction.Acknowledgement, persistedAt);
        await StartAsync(c, SlaAction.InitialCitizenContact, persistedAt);
        await StartAsync(c, SlaAction.InsuranceReferral, persistedAt);
    }

    public async Task StartUpdateObligationsAsync(EmergencyCase c, DateTime at)
    {
        await StartAsync(c, SlaAction.CriticalCaseUpdate, at);
        await StartAsync(c, SlaAction.RegularCaseUpdate, at);
    }

    public async Task StartAsync(EmergencyCase c, SlaAction action, DateTime at, int iteration = 1)
    {
        var factor = await GetAccelerationFactorAsync();
        foreach (var p in await PoliciesForAsync(action, c.Priority))
        {
            var alreadyOpen = await _instances.AnyAsync(i => i.CaseId == c.Id && i.PolicyId == p.Id
                && (i.Status == SlaInstanceStatus.Running || i.Status == SlaInstanceStatus.Warning));
            if (alreadyOpen) continue;
            await _instances.InsertAsync(new SlaInstance(GuidGenerator.Create(), c.Id, p, at, factor, iteration));
        }
    }

    /// <summary>Marks the open clocks of <paramref name="action"/> as met; recurring obligations restart while the case is active.</summary>
    public async Task MeetAsync(EmergencyCase c, SlaAction action, DateTime at)
    {
        var open = await _instances.GetListAsync(i => i.CaseId == c.Id && i.Action == action
            && (i.Status == SlaInstanceStatus.Running || i.Status == SlaInstanceStatus.Warning));
        foreach (var inst in open)
        {
            inst.Meet(at);
            await _instances.UpdateAsync(inst);
            var policy = await _policies.FindAsync(inst.PolicyId);
            var stillRelevant = action == SlaAction.EvacuationUpdate
                ? CaseStateMachines.IsEvacuationActive(c.EvacuationStatus)
                : c.IsActive;
            if (policy is { IsRecurring: true, IsActive: true } && stillRelevant)
            {
                var factor = await GetAccelerationFactorAsync();
                await _instances.InsertAsync(new SlaInstance(GuidGenerator.Create(), c.Id, policy, at, factor, inst.Iteration + 1));
            }
        }
    }

    public async Task CancelActionAsync(Guid caseId, SlaAction action)
    {
        var open = await _instances.GetListAsync(i => i.CaseId == caseId && i.Action == action
            && (i.Status == SlaInstanceStatus.Running || i.Status == SlaInstanceStatus.Warning));
        foreach (var i in open)
        {
            i.Cancel();
            await _instances.UpdateAsync(i);
        }
    }

    public async Task CancelAllAsync(Guid caseId, bool keepEvacuation = false)
    {
        var open = await _instances.GetListAsync(i => i.CaseId == caseId
            && (i.Status == SlaInstanceStatus.Running || i.Status == SlaInstanceStatus.Warning));
        foreach (var i in open.Where(i => !(keepEvacuation && i.Action == SlaAction.EvacuationUpdate)))
        {
            i.Cancel();
            await _instances.UpdateAsync(i);
        }
    }

    /// <summary>Restarts priority-dependent obligations after a priority change.</summary>
    public async Task OnPriorityChangedAsync(EmergencyCase c, DateTime at)
    {
        await CancelActionAsync(c.Id, SlaAction.CriticalCaseUpdate);
        await CancelActionAsync(c.Id, SlaAction.RegularCaseUpdate);
        if (c.Status is EmergencyCaseStatus.Assigned or EmergencyCaseStatus.InProgress)
        {
            await StartUpdateObligationsAsync(c, at);
        }
        if (c.Status == EmergencyCaseStatus.New)
        {
            await CancelActionAsync(c.Id, SlaAction.CriticalAcknowledgement);
            await CancelActionAsync(c.Id, SlaAction.Acknowledgement);
            await StartAsync(c, SlaAction.CriticalAcknowledgement, at);
            await StartAsync(c, SlaAction.Acknowledgement, at);
        }
    }

    /// <summary>
    /// Evaluates due clocks: raises warnings, detects breaches, creates escalations and notifies supervisors (and insurers when configured).
    /// Called periodically by the SLA background worker. Returns the number of state changes.
    /// </summary>
    public async Task<int> EvaluateAsync(DateTime now, int batchSize = 200)
    {
        var changed = 0;
        var due = await _instances.GetListAsync(i =>
            (i.Status == SlaInstanceStatus.Running && i.WarningAt <= now) ||
            (i.Status == SlaInstanceStatus.Warning && i.DueAt <= now));

        foreach (var inst in due.OrderBy(i => i.DueAt).Take(batchSize))
        {
            var c = await _cases.FindAsync(inst.CaseId);
            if (c is null)
            {
                inst.Cancel();
                await _instances.UpdateAsync(inst);
                continue;
            }

            if (inst.DueAt <= now)
            {
                await BreachAsync(inst, c, now);
            }
            else
            {
                inst.Status = SlaInstanceStatus.Warning;
                await _instances.UpdateAsync(inst);
                if (c.AssignedOfficerId.HasValue)
                {
                    await _notifications.NotifyUsersAsync(NotificationTemplates.SlaWarning, [c.AssignedOfficerId.Value],
                        Data(c, inst), c.Id, c.ReferenceNumber);
                }
                await PublishAsync(c, inst);
            }
            changed++;
        }
        return changed;
    }

    private async Task BreachAsync(SlaInstance inst, EmergencyCase c, DateTime now)
    {
        inst.Status = SlaInstanceStatus.Breached;
        inst.BreachedAt = now;
        await _instances.UpdateAsync(inst);

        var policy = await _policies.FindAsync(inst.PolicyId);
        var name = policy?.NameEn ?? inst.PolicyCode;
        var escalation = new Escalation(GuidGenerator.Create(), c.Id, EscalationType.SlaBreach,
            $"SLA breached: {name} (case {c.ReferenceNumber}, iteration {inst.Iteration})", now)
        {
            SlaInstanceId = inst.Id,
            TargetRole = MaakomRoles.OperationsSupervisor,
            Level = 1
        };

        Guid? insurerOrg = null;
        if (policy?.NotifyInsurer == true && c.InsuranceCompanyId.HasValue)
        {
            insurerOrg = (await _insurers.FindAsync(c.InsuranceCompanyId.Value))?.OrganizationId;
            escalation.TargetOrganizationId = insurerOrg;
        }
        await _escalations.InsertAsync(escalation);

        var (en, ar) = TimelineCatalog.TitleFor(TimelineCatalog.SlaBreached);
        await _timeline.InsertAsync(new CaseTimelineEvent(GuidGenerator.Create(), c.Id, TimelineCatalog.SlaBreached, CaseVisibility.Internal, en, ar, now)
        {
            DescriptionEn = $"{name} – target exceeded; escalated to operations supervisors.",
            DescriptionAr = $"{policy?.NameAr ?? inst.PolicyCode} – تم تجاوز المستهدف وتصعيد الحالة إلى المشرفين."
        });

        var data = Data(c, inst, policy);
        await _notifications.NotifyRoleAsync(NotificationTemplates.SlaBreach, MaakomRoles.OperationsSupervisor, null, data, c.Id, c.ReferenceNumber);
        if (insurerOrg.HasValue)
        {
            await _notifications.NotifyRoleAsync(NotificationTemplates.SlaBreach, MaakomRoles.InsuranceSupervisor, insurerOrg, data, c.Id, c.ReferenceNumber);
            await _notifications.NotifyRoleAsync(NotificationTemplates.SlaBreach, MaakomRoles.InsuranceOfficer, insurerOrg, data, c.Id, c.ReferenceNumber);
        }

        // Recurring obligations continue after a breach so the next update is still tracked.
        if (policy is { IsRecurring: true, IsActive: true } && c.IsActive)
        {
            var factor = await GetAccelerationFactorAsync();
            await _instances.InsertAsync(new SlaInstance(GuidGenerator.Create(), c.Id, policy, now, factor, inst.Iteration + 1));
        }

        await PublishAsync(c, inst);
    }

    private async Task PublishAsync(EmergencyCase c, SlaInstance inst)
    {
        await _localEvents.PublishAsync(new SlaStatusChangedEvent
        {
            CaseId = c.Id,
            ReferenceNumber = c.ReferenceNumber,
            PolicyCode = inst.PolicyCode,
            Status = inst.Status.ToString()
        }, onUnitOfWorkComplete: true);
        await _localEvents.PublishAsync(new CaseChangedEvent
        {
            CaseId = c.Id,
            ReferenceNumber = c.ReferenceNumber,
            ChangeType = "Sla" + inst.Status,
            CountryCode = c.CountryCode,
            Status = c.Status,
            Priority = c.Priority,
            Visibility = CaseVisibility.Internal,
            InsuranceCompanyId = c.ReferralStatus != InsuranceReferralStatus.NotReferred ? c.InsuranceCompanyId : null,
            OccurredAt = Clock.Now
        }, onUnitOfWorkComplete: true);
    }

    private static Dictionary<string, string?> Data(EmergencyCase c, SlaInstance inst, SlaPolicy? policy = null) => new()
    {
        ["caseReference"] = c.ReferenceNumber,
        ["policy"] = policy?.NameEn ?? inst.PolicyCode,
        ["policyAr"] = policy?.NameAr ?? inst.PolicyCode,
        ["priority"] = c.Priority.ToString(),
        ["country"] = c.CountryCode
    };

    private async Task<List<SlaPolicy>> PoliciesForAsync(SlaAction action, CasePriority priority)
    {
        var list = await _policies.GetListAsync(p => p.Action == action && p.IsActive);
        return list.Where(p => p.AppliesTo(priority)).ToList();
    }
}
