using Maakom.Cases;
using Maakom.Crash;
using Maakom.Gop;
using Maakom.Integration;
using Maakom.Integrations;
using Maakom.Notifications;
using Maakom.Security;
using Maakom.Settings;
using Maakom.Sla;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volo.Abp.BackgroundWorkers;
using Volo.Abp.DependencyInjection;
using Volo.Abp.DistributedLocking;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Settings;
using Volo.Abp.Threading;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace Maakom.BackgroundWorkers;

/// <summary>
/// Base for restart-safe periodic workers: all state lives in PostgreSQL, and a distributed lock (Redis in Docker)
/// guarantees a single active executor per job across instances.
/// </summary>
public abstract class MaakomWorkerBase : AsyncPeriodicBackgroundWorkerBase
{
    protected MaakomWorkerBase(AbpAsyncTimer timer, IServiceScopeFactory scopeFactory, IOptions<MaakomOptions> options, int? periodMs = null)
        : base(timer, scopeFactory)
    {
        Timer.Period = periodMs ?? Math.Max(1, options.Value.WorkerIntervalSeconds) * 1000;
    }

    protected abstract string LockName { get; }
    protected abstract Task RunAsync(IServiceProvider sp, CancellationToken ct);

    protected override async Task DoWorkAsync(PeriodicBackgroundWorkerContext workerContext)
    {
        var sp = workerContext.ServiceProvider;
        var locker = sp.GetRequiredService<IAbpDistributedLock>();
        await using var handle = await locker.TryAcquireAsync($"maakom:worker:{LockName}");
        if (handle is null) return;
        try
        {
            await RunAsync(sp, workerContext.CancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            sp.GetRequiredService<ILogger<MaakomWorkerBase>>().LogError(ex, "Background worker {Worker} failed; it will retry on the next cycle", LockName);
        }
    }
}

public class OutboxWorker : MaakomWorkerBase
{
    public OutboxWorker(AbpAsyncTimer timer, IServiceScopeFactory f, IOptions<MaakomOptions> o) : base(timer, f, o) { }
    protected override string LockName => "outbox";
    protected override async Task RunAsync(IServiceProvider sp, CancellationToken ct)
    {
        var dispatcher = sp.GetRequiredService<OutboxDispatcher>();
        while (await dispatcher.ProcessBatchAsync(20, ct) == 20 && !ct.IsCancellationRequested) { }
    }
}

public class SlaWorker : MaakomWorkerBase
{
    public SlaWorker(AbpAsyncTimer timer, IServiceScopeFactory f, IOptions<MaakomOptions> o) : base(timer, f, o) { }
    protected override string LockName => "sla";
    protected override async Task RunAsync(IServiceProvider sp, CancellationToken ct)
    {
        var uowManager = sp.GetRequiredService<IUnitOfWorkManager>();
        using var uow = uowManager.Begin(requiresNew: true, isTransactional: true);
        await sp.GetRequiredService<SlaManager>().EvaluateAsync(sp.GetRequiredService<IClock>().Now);
        await uow.CompleteAsync(ct);
    }
}

public class NotificationDeliveryWorker : MaakomWorkerBase
{
    public NotificationDeliveryWorker(AbpAsyncTimer timer, IServiceScopeFactory f, IOptions<MaakomOptions> o) : base(timer, f, o, 3000) { }
    protected override string LockName => "deliveries";
    protected override Task RunAsync(IServiceProvider sp, CancellationToken ct) => sp.GetRequiredService<NotificationDeliveryDispatcher>().ProcessBatchAsync(50, ct);
}

public class CrashTimeoutWorker : MaakomWorkerBase
{
    public CrashTimeoutWorker(AbpAsyncTimer timer, IServiceScopeFactory f, IOptions<MaakomOptions> o) : base(timer, f, o, 5000) { }
    protected override string LockName => "crash-timeout";
    protected override async Task RunAsync(IServiceProvider sp, CancellationToken ct)
    {
        var uowManager = sp.GetRequiredService<IUnitOfWorkManager>();
        var clock = sp.GetRequiredService<IClock>();
        List<Guid> ids;
        using (var uow = uowManager.Begin(requiresNew: true))
        {
            var repo = sp.GetRequiredService<IRepository<CrashEvent, Guid>>();
            var now = clock.Now;
            ids = (await repo.GetListAsync(e => e.Status == CrashEventStatus.PendingConfirmation && e.ConfirmationDeadline <= now, cancellationToken: ct)).Select(e => e.Id).ToList();
            await uow.CompleteAsync(ct);
        }
        foreach (var id in ids)
        {
            using var uow = uowManager.Begin(requiresNew: true, isTransactional: true);
            var repo = sp.GetRequiredService<IRepository<CrashEvent, Guid>>();
            var e = await repo.GetAsync(id, cancellationToken: ct);
            if (e.Status != CrashEventStatus.PendingConfirmation) continue;
            Guid? caseId = null;
            if (await sp.GetRequiredService<ISettingProvider>().GetAsync(MaakomSettingNames.CrashAutoCreateOnTimeout, true))
            {
                var c = await sp.GetRequiredService<CrashEventManager>().CreateCaseAsync(e, ActorScope.System, null, null, null, timedOut: true);
                caseId = c.Id;
            }
            e.TimeOut(caseId, clock.Now);
            await repo.UpdateAsync(e, cancellationToken: ct);
            await uow.CompleteAsync(ct);
        }
    }
}

public class GopExpiryWorker : MaakomWorkerBase
{
    public GopExpiryWorker(AbpAsyncTimer timer, IServiceScopeFactory f, IOptions<MaakomOptions> o) : base(timer, f, o, 60_000) { }
    protected override string LockName => "gop-expiry";
    protected override async Task RunAsync(IServiceProvider sp, CancellationToken ct)
    {
        var uowManager = sp.GetRequiredService<IUnitOfWorkManager>();
        using var uow = uowManager.Begin(requiresNew: true, isTransactional: true);
        var now = sp.GetRequiredService<IClock>().Now;
        var gops = sp.GetRequiredService<IRepository<GuaranteeOfPayment, Guid>>();
        var cases = sp.GetRequiredService<IRepository<EmergencyCase, Guid>>();
        var workflow = sp.GetRequiredService<CaseWorkflowManager>();
        foreach (var gop in await gops.GetListAsync(g => g.Status == GopStatus.Issued && g.ValidUntil < now, cancellationToken: ct))
        {
            gop.Expire();
            await gops.UpdateAsync(gop, cancellationToken: ct);
            var c = await cases.GetAsync(gop.CaseId, cancellationToken: ct);
            if (c.GopStatus == GopStatus.Issued)
            {
                await workflow.RecordTransitionAsync(c, c.ChangeGopStatus(GopStatus.Expired), $"GOP {gop.Reference} validity ended", ActorScope.System);
                await workflow.AddTimelineAsync(c, TimelineCatalog.GopExpired, CaseVisibility.Partner, ActorScope.System, gop.Reference);
                await workflow.SaveAsync(c, "GopExpired", CaseVisibility.Partner);
            }
        }
        await uow.CompleteAsync(ct);
    }
}

/// <summary>Data minimisation: removes precise coordinates from cases closed longer than the configured retention period.</summary>
public class RetentionWorker : MaakomWorkerBase
{
    public RetentionWorker(AbpAsyncTimer timer, IServiceScopeFactory f, IOptions<MaakomOptions> o) : base(timer, f, o, 3_600_000) { }
    protected override string LockName => "retention";
    protected override async Task RunAsync(IServiceProvider sp, CancellationToken ct)
    {
        var uowManager = sp.GetRequiredService<IUnitOfWorkManager>();
        using var uow = uowManager.Begin(requiresNew: true, isTransactional: true);
        var days = await sp.GetRequiredService<ISettingProvider>().GetAsync(MaakomSettingNames.RetentionClosedCaseLocationDays, 90);
        var cutoff = sp.GetRequiredService<IClock>().Now.AddDays(-days);
        var cases = sp.GetRequiredService<IRepository<EmergencyCase, Guid>>();
        var locations = sp.GetRequiredService<IRepository<CaseLocation, Guid>>();
        var closed = await cases.GetListAsync(c => (c.Status == EmergencyCaseStatus.Closed || c.Status == EmergencyCaseStatus.Cancelled)
                                                  && (c.ClosedAt ?? c.CancelledAt) < cutoff && c.Latitude != null, cancellationToken: ct);
        foreach (var c in closed.Take(200))
        {
            c.SetLocation(null, null, null, c.LocationText, c.City);
            await cases.UpdateAsync(c, cancellationToken: ct);
            foreach (var l in await locations.GetListAsync(l => l.CaseId == c.Id && l.Latitude != null, cancellationToken: ct))
            {
                l.Latitude = null;
                l.Longitude = null;
                await locations.UpdateAsync(l, cancellationToken: ct);
            }
        }
        await uow.CompleteAsync(ct);
    }
}

/// <summary>Delivers queued external notifications through the channel adapters (simulated gateways in the demo).</summary>
public class NotificationDeliveryDispatcher : ITransientDependency
{
    private readonly IRepository<NotificationDelivery, Guid> _deliveries;
    private readonly IEnumerable<IMessageChannelProvider> _providers;
    private readonly IUnitOfWorkManager _uow;
    private readonly IClock _clock;

    public NotificationDeliveryDispatcher(IRepository<NotificationDelivery, Guid> deliveries, IEnumerable<IMessageChannelProvider> providers, IUnitOfWorkManager uow, IClock clock)
    {
        _deliveries = deliveries;
        _providers = providers;
        _uow = uow;
        _clock = clock;
    }

    public async Task<int> ProcessBatchAsync(int batchSize, CancellationToken ct)
    {
        using var uow = _uow.Begin(requiresNew: true, isTransactional: true);
        var now = _clock.Now;
        var pending = (await _deliveries.GetListAsync(d => (d.Status == DeliveryStatus.Pending || d.Status == DeliveryStatus.Retrying) && d.NextAttemptAt <= now, cancellationToken: ct))
            .OrderBy(d => d.CreationTime).Take(batchSize).ToList();
        foreach (var d in pending)
        {
            var provider = _providers.FirstOrDefault(p => string.Equals(p.Channel, d.Channel.ToString(), StringComparison.OrdinalIgnoreCase));
            d.Attempts++;
            if (provider is null)
            {
                d.Status = DeliveryStatus.Failed;
                d.LastError = "No provider configured for channel";
                continue;
            }
            var result = await provider.SendAsync(new OutboundMessage(d.Recipient, d.Subject, d.Body, d.Language,
                new Dictionary<string, string> { ["template"] = d.TemplateCode, ["masked"] = d.RecipientMasked }), new IntegrationContext(d.Id.ToString(), d.Id.ToString()), ct);
            d.Provider = provider.GetType().Name;
            if (result.IsSuccess)
            {
                d.Status = DeliveryStatus.Simulated;
                d.SentAt = _clock.Now;
                d.ExternalMessageId = result.Value?.MessageId ?? result.ExternalReference;
                d.LastError = null;
            }
            else if (result.IsRetryable && d.Attempts < 5)
            {
                d.Status = DeliveryStatus.Retrying;
                d.NextAttemptAt = _clock.Now.AddSeconds(Math.Pow(3, d.Attempts) * 5);
                d.LastError = result.Error;
            }
            else
            {
                d.Status = DeliveryStatus.Failed;
                d.LastError = result.Error;
            }
        }
        await _deliveries.UpdateManyAsync(pending, cancellationToken: ct);
        await uow.CompleteAsync(ct);
        return pending.Count;
    }
}
