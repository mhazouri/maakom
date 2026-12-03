using Maakom.Cases;
using Maakom.Citizens;
using Maakom.Events;
using Maakom.Integrations;
using Maakom.Notifications;
using Maakom.Permissions;
using Maakom.Security;
using Maakom.Settings;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus.Local;
using Volo.Abp.Guids;
using Volo.Abp.Settings;
using Volo.Abp.Timing;

namespace Maakom.Crash;

/// <summary>Raises crash events (from a device signal or the simulator) and resolves them (confirm / cancel / timeout).</summary>
public class CrashEventManager : ITransientDependency
{
    private readonly IRepository<CrashEvent, Guid> _events;
    private readonly IRepository<Citizen, Guid> _citizens;
    private readonly ICrashDetectionProvider _provider;
    private readonly CaseIntakeService _intake;
    private readonly NotificationManager _notifications;
    private readonly ISettingProvider _settings;
    private readonly ILocalEventBus _localEvents;
    private readonly IGuidGenerator _guid;
    private readonly IClock _clock;

    public CrashEventManager(IRepository<CrashEvent, Guid> events, IRepository<Citizen, Guid> citizens, ICrashDetectionProvider provider,
        CaseIntakeService intake, NotificationManager notifications, ISettingProvider settings, ILocalEventBus localEvents, IGuidGenerator guid, IClock clock)
    {
        _events = events;
        _citizens = citizens;
        _provider = provider;
        _intake = intake;
        _notifications = notifications;
        _settings = settings;
        _localEvents = localEvents;
        _guid = guid;
        _clock = clock;
    }

    public async Task<CrashEvent> RaiseAsync(Guid citizenId, CrashSignal signal, string? countryCode, bool simulated)
    {
        if (!_provider.IsAcceptable(signal, out var reason))
        {
            throw new BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", $"Crash signal rejected: {reason}");
        }
        var citizen = await _citizens.GetAsync(citizenId);
        var seconds = await _settings.GetAsync(MaakomSettingNames.CrashConfirmationSeconds, 60);
        var e = new CrashEvent(_guid.Create(), citizen.Id, signal.DeviceId, signal.Source, signal.DetectedAtUtc, _clock.Now.AddSeconds(seconds),
            signal.Latitude, signal.Longitude, countryCode, simulated);
        await _events.InsertAsync(e, autoSave: true);
        await _notifications.NotifyCitizenAsync(NotificationTemplates.CrashDetected, citizen.Id, new Dictionary<string, string?> { ["seconds"] = seconds.ToString() });
        await _localEvents.PublishAsync(new CrashEventRaisedEvent { CitizenId = citizen.Id, CrashEventId = e.Id, ConfirmationDeadline = e.ConfirmationDeadline }, onUnitOfWorkComplete: true);
        return e;
    }

    public async Task<EmergencyCase> CreateCaseAsync(CrashEvent e, ActorScope actor, string? description, double? lat, double? lng, bool timedOut)
    {
        var result = await _intake.CreateAsync(new IntakeRequest
        {
            Source = CaseSource.CrashDetection,
            ClientRequestId = $"crash-{e.Id}",
            CitizenId = e.CitizenId,
            Category = EmergencyCategory.Accident,
            LifeThreatening = timedOut,
            Priority = timedOut ? CasePriority.Critical : CasePriority.High,
            Description = description ?? (timedOut
                ? "Possible accident detected (simulated signal); the citizen did not respond within the confirmation window."
                : "Accident confirmed by the citizen after a detected crash (simulated signal)."),
            CountryCode = e.CountryCode,
            Latitude = lat ?? e.Latitude,
            Longitude = lng ?? e.Longitude,
            LocationSource = CaseLocationSource.CrashEvent
        }, actor);
        return result.Case;
    }
}

/// <summary>Citizen side of crash detection: see pending crash alerts and confirm or cancel them.</summary>
[Authorize(MaakomPermissions.Citizen.SelfService)]
public class CrashEventAppService : MaakomAppService
{
    private readonly IRepository<CrashEvent, Guid> _events;
    private readonly CrashEventManager _manager;

    public CrashEventAppService(IRepository<CrashEvent, Guid> events, CrashEventManager manager)
    {
        _events = events;
        _manager = manager;
    }

    private async Task<(CrashEvent Event, ActorScope Actor)> LoadOwnAsync(Guid id)
    {
        var actor = await GetActorAsync();
        var e = await _events.FindAsync(id);
        if (e is null || !actor.IsCitizen || e.CitizenId != actor.CitizenId) throw new EntityNotFoundException(typeof(CrashEvent), id);
        return (e, actor);
    }

    public async Task<List<CrashEventDto>> GetPendingAsync()
    {
        var actor = await GetActorAsync();
        if (!actor.IsCitizen) return new();
        var list = await _events.GetListAsync(x => x.CitizenId == actor.CitizenId && x.Status == CrashEventStatus.PendingConfirmation);
        return list.OrderByDescending(x => x.DetectedAt).Select(x => Map(x, null)).ToList();
    }

    public async Task<CrashEventDto> GetAsync(Guid id)
    {
        var (e, _) = await LoadOwnAsync(id);
        string? reference = e.CaseId.HasValue ? (await CaseRepository.FindAsync(e.CaseId.Value))?.ReferenceNumber : null;
        return Map(e, reference);
    }

    /// <summary>The citizen confirms the emergency: an emergency case is created.</summary>
    [Authorize(MaakomPermissions.Citizen.Sos)]
    public async Task<CrashEventDto> ConfirmAsync(Guid id, ConfirmCrashInput input)
    {
        var (e, actor) = await LoadOwnAsync(id);
        if (e.Status != CrashEventStatus.PendingConfirmation)
        {
            throw new BusinessException(MaakomErrorCodes.InvalidTransition).WithData("machine", "CrashEvent").WithData("from", e.Status.ToString()).WithData("to", "Confirmed");
        }
        var c = await _manager.CreateCaseAsync(e, actor, input.Description, input.Latitude, input.Longitude, timedOut: false);
        e.Confirm(c.Id, Clock.Now);
        await _events.UpdateAsync(e, autoSave: true);
        await Audit.LogAsync(actor, "Crash.Confirmed", nameof(CrashEvent), e.Id, c.Id);
        return Map(e, c.ReferenceNumber);
    }

    /// <summary>The citizen cancels a false alarm: no emergency case is created.</summary>
    public async Task<CrashEventDto> CancelAsync(Guid id)
    {
        var (e, actor) = await LoadOwnAsync(id);
        e.Cancel(Clock.Now);
        await _events.UpdateAsync(e, autoSave: true);
        await Audit.LogAsync(actor, "Crash.Cancelled", nameof(CrashEvent), e.Id);
        return Map(e, null);
    }

    public static CrashEventDto Map(CrashEvent e, string? caseReference) => new()
    {
        Id = e.Id, CitizenId = e.CitizenId, Status = e.Status.ToString(), DetectedAt = e.DetectedAt, ConfirmationDeadline = e.ConfirmationDeadline,
        Latitude = e.Latitude, Longitude = e.Longitude, CountryCode = e.CountryCode, CaseId = e.CaseId, CaseReference = caseReference, IsSimulated = e.IsSimulated
    };
}
