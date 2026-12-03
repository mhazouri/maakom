using Maakom.Admin;
using Maakom.Cases;
using Maakom.Citizens;
using Maakom.Common;
using Maakom.Crash;
using Maakom.Data;
using Maakom.Evacuation;
using Maakom.Gop;
using Maakom.Hospitals;
using Maakom.Insurance;
using Maakom.Integration;
using Maakom.Integrations;
using Maakom.Notifications;
using Maakom.Permissions;
using Maakom.Settings;
using Maakom.Sla;
using Maakom.Travel;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.SettingManagement;
using Volo.Abp.Settings;
using Volo.Abp.Uow;

namespace Maakom.Simulation;

/// <summary>
/// Integration Simulator (demonstration only). Every action goes through the real integration path: the simulated external
/// system emits a signed webhook that the platform verifies, deduplicates and processes – no frontend state is faked.
/// </summary>
[Authorize(MaakomPermissions.Simulator.Default)]
public class SimulatorAppService : MaakomAppService
{
    private readonly IExternalSystemSimulator _simulator;
    private readonly IRepository<Citizen, Guid> _citizens;
    private readonly IRepository<CitizenCoverage, Guid> _coverages;
    private readonly IRepository<TravelRecord, Guid> _trips;
    private readonly IRepository<BorderCrossingEvent, Guid> _borderEvents;
    private readonly IRepository<InsuranceCompany, Guid> _insurers;
    private readonly IRepository<Hospital, Guid> _hospitals;
    private readonly IRepository<GuaranteeOfPayment, Guid> _gops;
    private readonly IRepository<MedicalEvacuation, Guid> _evacuations;
    private readonly IRepository<TransportProvider, Guid> _providers;
    private readonly IRepository<NotificationDelivery, Guid> _deliveries;
    private readonly IRepository<IntegrationEvent, Guid> _integrationEvents;
    private readonly IRepository<OutboxMessage, Guid> _outbox;
    private readonly IRepository<SlaInstance, Guid> _sla;
    private readonly IIdentityUserRepository _users;
    private readonly CrashEventManager _crash;
    private readonly SlaManager _slaManager;
    private readonly ISettingManager _settingManager;
    private readonly DemoDataResetService _reset;

    public SimulatorAppService(
        IExternalSystemSimulator simulator,
        IRepository<Citizen, Guid> citizens,
        IRepository<CitizenCoverage, Guid> coverages,
        IRepository<TravelRecord, Guid> trips,
        IRepository<BorderCrossingEvent, Guid> borderEvents,
        IRepository<InsuranceCompany, Guid> insurers,
        IRepository<Hospital, Guid> hospitals,
        IRepository<GuaranteeOfPayment, Guid> gops,
        IRepository<MedicalEvacuation, Guid> evacuations,
        IRepository<TransportProvider, Guid> providers,
        IRepository<NotificationDelivery, Guid> deliveries,
        IRepository<IntegrationEvent, Guid> integrationEvents,
        IRepository<OutboxMessage, Guid> outbox,
        IRepository<SlaInstance, Guid> sla,
        IIdentityUserRepository users,
        CrashEventManager crash,
        SlaManager slaManager,
        ISettingManager settingManager,
        DemoDataResetService reset)
    {
        _simulator = simulator;
        _citizens = citizens;
        _coverages = coverages;
        _trips = trips;
        _borderEvents = borderEvents;
        _insurers = insurers;
        _hospitals = hospitals;
        _gops = gops;
        _evacuations = evacuations;
        _providers = providers;
        _deliveries = deliveries;
        _integrationEvents = integrationEvents;
        _outbox = outbox;
        _sla = sla;
        _users = users;
        _crash = crash;
        _slaManager = slaManager;
        _settingManager = settingManager;
        _reset = reset;
    }

    public async Task<SimulatorStatusDto> GetStatusAsync()
    {
        EnsureDemoMode();
        var (ok, error) = await _simulator.PingAsync();
        var behaviors = ok ? await _simulator.GetBehaviorsAsync() : Array.Empty<SimulatedProviderBehavior>();
        return new SimulatorStatusDto
        {
            DemoMode = Options.DemoMode,
            MockServicesReachable = ok,
            MockServicesError = error,
            SlaAccelerationFactor = await SettingProvider.GetAsync(MaakomSettingNames.SlaAccelerationFactor, 1),
            PendingOutbox = await _outbox.CountAsync(m => m.ProcessedAt == null && !m.DeadLettered),
            DeadLetteredOutbox = await _outbox.CountAsync(m => m.DeadLettered && m.ProcessedAt == null),
            PendingDeliveries = await _deliveries.CountAsync(d => d.Status == DeliveryStatus.Pending || d.Status == DeliveryStatus.Retrying),
            Behaviors = behaviors.Select(b => new ProviderBehaviorDto
            {
                Provider = b.Provider, Code = b.Code, Behavior = Enum.TryParse<SimulatedBehavior>(b.Behavior, true, out var sb) ? sb : SimulatedBehavior.Success,
                DelaySeconds = b.DelaySeconds, AutoRespond = b.AutoRespond
            }).ToList()
        };
    }

    public async Task<List<SimulatorCitizenDto>> GetCitizensAsync(string? filter = null)
    {
        EnsureDemoMode();
        var citizens = await _citizens.GetListAsync();
        if (!string.IsNullOrWhiteSpace(filter)) citizens = citizens.Where(c => c.FullNameEn.Contains(filter, StringComparison.OrdinalIgnoreCase) || c.FullNameAr.Contains(filter)).ToList();
        var now = Clock.Now;
        var coverages = await _coverages.GetListAsync();
        var trips = await _trips.GetListAsync(t => t.Status == TravelRecordStatus.Abroad);
        var activeCases = (await CaseRepository.GetListAsync(c => c.Status == EmergencyCaseStatus.New || c.Status == EmergencyCaseStatus.Acknowledged ||
                                                                 c.Status == EmergencyCaseStatus.Assigned || c.Status == EmergencyCaseStatus.InProgress))
            .GroupBy(c => c.CitizenId).ToDictionary(g => g.Key ?? Guid.Empty, g => g.Count());
        var userIds = citizens.Where(c => c.UserId.HasValue).Select(c => c.UserId!.Value).ToList();
        var users = (await _users.GetListByIdsAsync(userIds)).ToDictionary(u => u.Id, u => u.UserName);
        return citizens.OrderBy(c => c.UserId.HasValue ? 0 : 1).ThenBy(c => c.FullNameEn).Select(c =>
        {
            var cov = coverages.Where(x => x.CitizenId == c.Id && (x.Status == CitizenCoverageStatus.Active || x.Status == CitizenCoverageStatus.PendingVerification))
                .OrderByDescending(x => x.ActivatedAt).FirstOrDefault();
            return new SimulatorCitizenDto
            {
                Id = c.Id,
                FullNameEn = c.FullNameEn,
                FullNameAr = c.FullNameAr,
                NationalIdMasked = Masking.MaskNationalId(c.NationalId),
                UserName = c.UserId.HasValue ? users.GetValueOrDefault(c.UserId.Value) : null,
                CoverageStatus = cov?.Status.ToString() ?? "Inactive",
                CurrentCountry = trips.Where(t => t.CitizenId == c.Id).OrderByDescending(t => t.DepartedAt).FirstOrDefault()?.DestinationCountryCode,
                ActiveCases = activeCases.GetValueOrDefault(c.Id)
            };
        }).ToList();
    }

    /// <summary>Simulated border control publishes a departure/arrival event (signed webhook → inbox dedup → travel &amp; coverage rules).</summary>
    [UnitOfWork(IsDisabled = true)]
    public async Task<List<BorderEventDto>> TriggerBorderEventAsync(SimulateBorderEventInput input)
    {
        EnsureDemoMode();
        var actor = await GetActorAsync();
        var citizen = await _citizens.GetAsync(input.CitizenId);
        var eventId = string.IsNullOrWhiteSpace(input.ReuseEventId) ? $"BC-{Clock.Now:yyyyMMddHHmmss}-{Random.Shared.Next(1000, 9999)}" : input.ReuseEventId!;
        var notification = new BorderCrossingNotification(eventId, citizen.NationalId, input.Direction, (input.OccurredAt ?? Clock.Now).ToUniversalTime(),
            input.CountryCode.ToUpperInvariant(), input.PortOfEntry ?? (input.Direction == "Departure" ? "RUH – King Khalid International (simulated)" : "JED – King Abdulaziz International (simulated)"),
            input.TravelReference ?? $"SV{Random.Shared.Next(100, 999)}");
        await _simulator.EmitBorderEventAsync(notification, input.DeliveryCount);
        using (var uow = UnitOfWorkManager.Begin(requiresNew: true))
        {
            await Audit.LogAsync(actor, "Simulator.BorderEvent", nameof(BorderCrossingEvent), eventId, details: $"direction={input.Direction}; country={input.CountryCode}; deliveries={input.DeliveryCount}");
            await uow.CompleteAsync();
        }
        return await GetBorderEventsAsync(input.CitizenId);
    }

    public async Task<List<BorderEventDto>> GetBorderEventsAsync(Guid? citizenId = null)
    {
        EnsureDemoMode();
        var events = citizenId.HasValue
            ? await _borderEvents.GetListAsync(e => e.CitizenId == citizenId)
            : (await _borderEvents.GetQueryableAsync()).OrderByDescending(e => e.ReceivedAt).Take(50).ToList();
        var names = (await _citizens.GetListAsync()).ToDictionary(c => c.Id, c => c.FullNameEn);
        return events.OrderByDescending(e => e.ReceivedAt).Take(50).Select(e => new BorderEventDto
        {
            Id = e.Id, ExternalEventId = e.ExternalEventId, NationalIdMasked = Masking.MaskNationalId(e.NationalId),
            CitizenName = e.CitizenId.HasValue ? names.GetValueOrDefault(e.CitizenId.Value) : null, Direction = e.Direction.ToString(),
            OccurredAt = e.OccurredAt, ReceivedAt = e.ReceivedAt, CountryCode = e.CountryCode, PortOfEntry = e.PortOfEntry,
            TravelReference = e.TravelReference, Status = e.Status.ToString(), ProcessingNotes = e.ProcessingNotes
        }).ToList();
    }

    [UnitOfWork(IsDisabled = true)]
    public async Task<SimulatorStatusDto> SetBehaviorAsync(ProviderBehaviorDto input)
    {
        EnsureDemoMode();
        await _simulator.SetBehaviorAsync(new SimulatedProviderBehavior(input.Provider, input.Code, input.Behavior.ToString(), Math.Clamp(input.DelaySeconds, 0, 300), input.AutoRespond));
        return await GetStatusAsync();
    }

    /// <summary>Simulated insurer system responds to a referral or GOP request through its signed webhook.</summary>
    [UnitOfWork(IsDisabled = true)]
    public async Task<string> SimulateInsurerResponseAsync(SimulateInsurerResponseInput input)
    {
        EnsureDemoMode();
        string code;
        SimulatedWebhookEvent evt;
        using (var uow = UnitOfWorkManager.Begin(requiresNew: true))
        {
            var c = await CaseRepository.GetAsync(input.CaseId);
            if (c.InsuranceCompanyId is null) throw new BusinessException(MaakomErrorCodes.InsurerNotAssigned);
            var insurer = await _insurers.GetAsync(c.InsuranceCompanyId.Value);
            code = insurer.Code;
            var eventId = $"{insurer.Code}-{Guid.NewGuid():N}";
            var externalRef = c.ExternalInsurerReference ?? $"{insurer.Code}-CLM-{Random.Shared.Next(100000, 999999)}";
            switch (input.Action)
            {
                case "acknowledge": evt = new(eventId, "referral.acknowledged", c.Id, c.ReferenceNumber, externalRef); break;
                case "accept": evt = new(eventId, "referral.accepted", c.Id, c.ReferenceNumber, externalRef, input.Reason); break;
                case "reject": evt = new(eventId, "referral.rejected", c.Id, c.ReferenceNumber, externalRef, input.Reason ?? "Policy exclusion (simulated)"); break;
                case "issue-gop":
                case "reject-gop":
                    var gop = (await _gops.GetListAsync(g => g.CaseId == c.Id && (g.Status == GopStatus.Requested || g.Status == GopStatus.UnderReview || g.Status == GopStatus.Approved)))
                        .OrderByDescending(g => g.RequestedAt).FirstOrDefault() ?? throw new BusinessException(MaakomErrorCodes.GopNotFoundForCase);
                    evt = input.Action == "issue-gop"
                        ? new(eventId, "gop.issued", c.Id, c.ReferenceNumber, $"{insurer.Code}-GOP-{Random.Shared.Next(10000, 99999)}", null,
                            input.Amount ?? gop.RequestedAmount ?? 25000m, input.Currency ?? gop.Currency, gop.Reference, 30)
                        : new(eventId, "gop.rejected", c.Id, c.ReferenceNumber, null, input.Reason ?? "Not covered (simulated)", GopReference: gop.Reference);
                    break;
                default: throw new BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", "Unknown insurer action.");
            }
            await uow.CompleteAsync();
        }
        await _simulator.EmitWebhookAsync("insurer", code, evt);
        return evt.EventId;
    }

    /// <summary>Simulated hospital system responds (accept / decline / admit / treatment started / discharge).</summary>
    [UnitOfWork(IsDisabled = true)]
    public async Task<string> SimulateHospitalResponseAsync(SimulateHospitalResponseInput input)
    {
        EnsureDemoMode();
        string code;
        SimulatedWebhookEvent evt;
        using (var uow = UnitOfWorkManager.Begin(requiresNew: true))
        {
            var c = await CaseRepository.GetAsync(input.CaseId);
            if (c.HospitalId is null) throw new BusinessException(MaakomErrorCodes.HospitalRequired);
            var hospital = await _hospitals.GetAsync(c.HospitalId.Value);
            code = hospital.Code;
            var type = input.Action switch
            {
                "accept" => "admission.accepted",
                "decline" => "admission.declined",
                "admit" => "patient.admitted",
                "treatment" => "treatment.started",
                "discharge" => "patient.discharged",
                _ => throw new BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", "Unknown hospital action.")
            };
            evt = new SimulatedWebhookEvent($"{hospital.Code}-{Guid.NewGuid():N}", type, c.Id, c.ReferenceNumber, $"{hospital.Code}-ADM-{Random.Shared.Next(1000, 9999)}",
                input.Reason, Ward: input.Action == "accept" ? "Emergency Department" : null);
            await uow.CompleteAsync();
        }
        await _simulator.EmitWebhookAsync("hospital", code, evt);
        return evt.EventId;
    }

    /// <summary>Simulated evacuation provider reports a milestone.</summary>
    [UnitOfWork(IsDisabled = true)]
    public async Task<string> SimulateEvacuationUpdateAsync(SimulateEvacuationUpdateInput input)
    {
        EnsureDemoMode();
        string code;
        SimulatedWebhookEvent evt;
        using (var uow = UnitOfWorkManager.Begin(requiresNew: true))
        {
            var c = await CaseRepository.GetAsync(input.CaseId);
            var evac = (await _evacuations.GetListAsync(e => e.CaseId == c.Id)).OrderByDescending(e => e.RequestedAt).FirstOrDefault()
                       ?? throw new BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", "No evacuation for this case.");
            if (evac.TransportProviderId is null) throw new BusinessException(MaakomErrorCodes.EvacuationPrerequisitesMissing).WithData("missing", "evacuation provider");
            code = (await _providers.GetAsync(evac.TransportProviderId.Value)).Code;
            evt = new SimulatedWebhookEvent($"{code}-{Guid.NewGuid():N}", "evacuation.milestone", c.Id, c.ReferenceNumber, evac.ProviderReference, input.Note, Milestone: input.Milestone.ToString());
            await uow.CompleteAsync();
        }
        await _simulator.EmitWebhookAsync("evacuation", code, evt);
        return evt.EventId;
    }

    /// <summary>Simulated crash-detection signal for a citizen device (requires the citizen's consent).</summary>
    public async Task<CrashEventDto> TriggerCrashAsync(SimulateCrashInput input)
    {
        EnsureDemoMode();
        var actor = await GetActorAsync();
        var citizen = await _citizens.GetAsync(input.CitizenId);
        Require(citizen.CrashDetectionConsent, "The citizen has not consented to crash detection (enable it in the citizen app settings).");
        var trip = (await _trips.GetListAsync(t => t.CitizenId == citizen.Id && t.Status == TravelRecordStatus.Abroad)).OrderByDescending(t => t.DepartedAt).FirstOrDefault();
        var e = await _crash.RaiseAsync(citizen.Id, new CrashSignal("simulator-device", Clock.Now, input.Latitude, input.Longitude, "Simulator", 0.9),
            input.CountryCode ?? trip?.DestinationCountryCode, simulated: true);
        await Audit.LogAsync(actor, "Simulator.CrashEvent", nameof(CrashEvent), e.Id, details: "simulated signal");
        return CrashEventAppService.Map(e, null);
    }

    /// <summary>Accelerates (or restores) SLA clocks so escalation can be observed during the evaluation.</summary>
    public async Task<SimulatorStatusDto> SetSlaAccelerationAsync(int factor)
    {
        EnsureDemoMode();
        Require(factor is >= 1 and <= 3600, "Factor must be between 1 and 3600.");
        var actor = await GetActorAsync();
        await _settingManager.SetGlobalAsync(MaakomSettingNames.SlaAccelerationFactor, factor.ToString());
        var policies = (await LazyServiceProvider.LazyGetRequiredService<IRepository<SlaPolicy, Guid>>().GetListAsync()).ToDictionary(p => p.Id);
        foreach (var inst in await _sla.GetListAsync(s => s.Status == SlaInstanceStatus.Running || s.Status == SlaInstanceStatus.Warning))
        {
            if (!policies.TryGetValue(inst.PolicyId, out var p)) continue;
            var target = TimeSpan.FromSeconds((double)p.TargetSeconds / factor);
            inst.AccelerationFactor = factor;
            inst.DueAt = inst.StartedAt + target;
            inst.WarningAt = inst.StartedAt + TimeSpan.FromSeconds(target.TotalSeconds * p.WarningPercent / 100.0);
            await _sla.UpdateAsync(inst);
        }
        await Audit.LogAsync(actor, "Simulator.SlaAcceleration", "Settings", "sla", details: $"factor={factor}");
        await CurrentUnitOfWork!.SaveChangesAsync();
        return await GetStatusAsync();
    }

    /// <summary>Runs the SLA evaluation immediately (the background worker also runs it every few seconds).</summary>
    public async Task<int> EvaluateSlaNowAsync()
    {
        EnsureDemoMode();
        return await _slaManager.EvaluateAsync(Clock.Now);
    }

    /// <summary>Local notification delivery inbox: simulated SMS / WhatsApp / e-mail / push messages.</summary>
    public async Task<PagedResultDto<NotificationDeliveryDto>> GetDeliveriesAsync(PagedResultRequestDto input, NotificationChannel? channel = null)
    {
        EnsureDemoMode();
        var q = await _deliveries.GetQueryableAsync();
        if (channel.HasValue) q = q.Where(d => d.Channel == channel);
        var total = await AsyncExecuter.CountAsync(q);
        var list = await AsyncExecuter.ToListAsync(q.OrderByDescending(d => d.CreationTime).Skip(input.SkipCount).Take(input.MaxResultCount));
        return new PagedResultDto<NotificationDeliveryDto>(total, list.Select(d => new NotificationDeliveryDto
        {
            Id = d.Id, Channel = d.Channel, RecipientMasked = d.RecipientMasked, Language = d.Language, Subject = d.Subject, Body = d.Body,
            TemplateCode = d.TemplateCode, CaseId = d.CaseId, Status = d.Status, Provider = d.Provider, ExternalMessageId = d.ExternalMessageId,
            Attempts = d.Attempts, CreationTime = d.CreationTime, SentAt = d.SentAt, DeliveredAt = d.DeliveredAt, LastError = d.LastError
        }).ToList());
    }

    public async Task<PagedResultDto<IntegrationEventDto>> GetIntegrationEventsAsync(PagedResultRequestDto input, Guid? caseId = null)
    {
        var q = await _integrationEvents.GetQueryableAsync();
        if (caseId.HasValue) q = q.Where(e => e.CaseId == caseId);
        var total = await AsyncExecuter.CountAsync(q);
        var list = await AsyncExecuter.ToListAsync(q.OrderByDescending(e => e.CreatedAt).Skip(input.SkipCount).Take(input.MaxResultCount));
        return new PagedResultDto<IntegrationEventDto>(total, list.Select(e => new IntegrationEventDto
        {
            Id = e.Id, Provider = e.Provider, Direction = e.Direction, Operation = e.Operation, Status = e.Status, IdempotencyKey = e.IdempotencyKey,
            ExternalReference = e.ExternalReference, CaseId = e.CaseId, CaseReference = e.CaseReference, Attempts = e.Attempts, HttpStatus = e.HttpStatus,
            ElapsedMilliseconds = e.ElapsedMilliseconds, PayloadSummary = e.PayloadSummary, Error = e.Error, CreatedAt = e.CreatedAt,
            CompletedAt = e.CompletedAt, CorrelationId = e.CorrelationId
        }).ToList());
    }

    public async Task<List<OutboxMessageDto>> GetOutboxAsync(bool pendingOnly = true)
    {
        var q = await _outbox.GetQueryableAsync();
        if (pendingOnly) q = q.Where(m => m.ProcessedAt == null);
        return (await AsyncExecuter.ToListAsync(q.OrderByDescending(m => m.OccurredAt).Take(100))).Select(m => new OutboxMessageDto
        {
            Id = m.Id, EventType = m.EventType, OccurredAt = m.OccurredAt, ProcessedAt = m.ProcessedAt, NextAttemptAt = m.NextAttemptAt,
            Attempts = m.Attempts, LastError = m.LastError, DeadLettered = m.DeadLettered, CaseId = m.CaseId
        }).ToList();
    }

    /// <summary>Re-queues a dead-lettered outbox message (e.g. after fixing the simulated provider behaviour).</summary>
    public async Task RetryOutboxAsync(Guid id)
    {
        var actor = await GetActorAsync();
        var m = await _outbox.GetAsync(id);
        Require(m.ProcessedAt is null, "The message was already processed.");
        m.DeadLettered = false;
        m.Attempts = 0;
        m.NextAttemptAt = Clock.Now;
        await _outbox.UpdateAsync(m);
        await Audit.LogAsync(actor, "Simulator.OutboxRetry", nameof(OutboxMessage), m.Id, m.CaseId);
    }

    /// <summary>Resets all demonstration data. Disabled outside the demonstration environment.</summary>
    [Authorize(MaakomPermissions.Simulator.ResetDemo)]
    [UnitOfWork(IsDisabled = true)]
    public async Task<string> ResetDemoDataAsync()
    {
        EnsureDemoMode();
        var actor = await GetActorAsync();
        var summary = await _reset.ResetAsync();
        using (var uow = UnitOfWorkManager.Begin(requiresNew: true))
        {
            await Audit.LogAsync(actor, "Simulator.DemoReset", "Demo", "all", details: summary);
            await uow.CompleteAsync();
        }
        return summary;
    }
}
