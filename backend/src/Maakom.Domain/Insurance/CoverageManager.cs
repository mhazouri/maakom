using Maakom.Cases;
using Maakom.Citizens;
using Maakom.Common;
using Maakom.Events;
using Maakom.Integration;
using Maakom.Integrations;
using Maakom.Notifications;
using Maakom.Security;
using Maakom.Settings;
using Maakom.Travel;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.EventBus.Local;
using Volo.Abp.Settings;

namespace Maakom.Insurance;

public sealed record BorderEventOutcome(BorderCrossingEvent Event, bool IsDuplicate, CitizenCoverage? Coverage);

public sealed record EligibilityDecision(CoverageVerificationStatus Decision, string ReasonEn, CitizenCoverage? Coverage, InsurancePolicy? Policy, InsuranceCompany? Insurer);

/// <summary>
/// Travel and coverage rules: border-event processing (validation, deduplication, ordering), demonstration coverage
/// activation / termination, configurable insurer allocation (single insurer, round robin or weighted pool) and
/// per-incident eligibility evaluation. Coverage eligibility is deliberately separate from emergency case registration.
/// </summary>
public class CoverageManager : DomainService
{
    private readonly IRepository<Citizen, Guid> _citizens;
    private readonly IRepository<TravelRecord, Guid> _trips;
    private readonly IRepository<BorderCrossingEvent, Guid> _events;
    private readonly IRepository<CitizenCoverage, Guid> _coverages;
    private readonly IRepository<InsurancePolicy, Guid> _policies;
    private readonly IRepository<InsuranceCompany, Guid> _insurers;
    private readonly IRepository<EmergencyCase, Guid> _cases;
    private readonly CaseWorkflowManager _workflow;
    private readonly NotificationManager _notifications;
    private readonly OutboxWriter _outbox;
    private readonly ReferenceGenerator _references;
    private readonly ISettingProvider _settings;
    private readonly ILocalEventBus _localEvents;

    public CoverageManager(
        IRepository<Citizen, Guid> citizens,
        IRepository<TravelRecord, Guid> trips,
        IRepository<BorderCrossingEvent, Guid> events,
        IRepository<CitizenCoverage, Guid> coverages,
        IRepository<InsurancePolicy, Guid> policies,
        IRepository<InsuranceCompany, Guid> insurers,
        IRepository<EmergencyCase, Guid> cases,
        CaseWorkflowManager workflow,
        NotificationManager notifications,
        OutboxWriter outbox,
        ReferenceGenerator references,
        ISettingProvider settings,
        ILocalEventBus localEvents)
    {
        _citizens = citizens;
        _trips = trips;
        _events = events;
        _coverages = coverages;
        _policies = policies;
        _insurers = insurers;
        _cases = cases;
        _workflow = workflow;
        _notifications = notifications;
        _outbox = outbox;
        _references = references;
        _settings = settings;
        _localEvents = localEvents;
    }

    public async Task<BorderEventOutcome> ProcessBorderEventAsync(BorderCrossingNotification n, string? correlationId)
    {
        var existing = await _events.FirstOrDefaultAsync(e => e.ExternalEventId == n.EventId);
        if (existing is not null)
        {
            return new BorderEventOutcome(existing, true, null);
        }

        if (!Enum.TryParse<BorderCrossingDirection>(n.Direction, true, out var direction))
        {
            throw new Volo.Abp.BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", "Unknown border crossing direction.");
        }
        if (string.IsNullOrWhiteSpace(n.NationalId) || n.NationalId.Length != MaakomConsts.NationalIdLength || !n.NationalId.All(char.IsDigit))
        {
            throw new Volo.Abp.BusinessException(MaakomErrorCodes.ValidationFailed).WithData("message", "Invalid national identifier format.");
        }

        var ev = new BorderCrossingEvent(GuidGenerator.Create(), n.EventId, n.NationalId, direction,
            DateTime.SpecifyKind(n.OccurredAtUtc, DateTimeKind.Utc), Clock.Now, n.CountryCode.ToUpperInvariant())
        {
            PortOfEntry = n.PortOfEntry,
            TravelReference = n.TravelReference,
            CorrelationId = correlationId
        };

        var citizen = await _citizens.FirstOrDefaultAsync(c => c.NationalId == n.NationalId);
        if (citizen is null)
        {
            ev.Status = BorderEventProcessingStatus.Ignored;
            ev.ProcessingNotes = "Traveller is not a registered programme beneficiary.";
            await _events.InsertAsync(ev, autoSave: true);
            return new BorderEventOutcome(ev, false, null);
        }
        ev.CitizenId = citizen.Id;

        var latest = (await _events.GetListAsync(e => e.CitizenId == citizen.Id
                && (e.Status == BorderEventProcessingStatus.Processed || e.Status == BorderEventProcessingStatus.OutOfOrder)))
            .OrderByDescending(e => e.OccurredAt).FirstOrDefault();

        CitizenCoverage? coverage = null;
        if (latest is not null && latest.OccurredAt > ev.OccurredAt)
        {
            await ReconcileLateEventAsync(citizen, ev, latest);
        }
        else if (direction == BorderCrossingDirection.Departure)
        {
            coverage = await HandleDepartureAsync(citizen, ev);
        }
        else
        {
            coverage = await HandleArrivalAsync(citizen, ev);
        }

        await _events.InsertAsync(ev, autoSave: true);
        return new BorderEventOutcome(ev, false, coverage);
    }

    private async Task<CitizenCoverage?> HandleDepartureAsync(Citizen citizen, BorderCrossingEvent ev)
    {
        var open = await _trips.GetListAsync(t => t.CitizenId == citizen.Id && t.Status == TravelRecordStatus.Abroad && t.Source == TravelRecordSource.BorderEvent);
        foreach (var t in open)
        {
            // A new departure without a recorded arrival: close the previous trip (data-quality note) and end its coverage.
            t.MarkReturned(ev.OccurredAt, null);
            t.Notes = "Closed automatically: new departure received without a recorded arrival.";
            await _trips.UpdateAsync(t);
            await TerminateCoverageForTripAsync(t, ev.OccurredAt, "Superseded by a new trip.");
        }

        var trip = new TravelRecord(GuidGenerator.Create(), citizen.Id, ev.CountryCode, ev.OccurredAt, TravelRecordSource.BorderEvent)
        {
            TravelReference = ev.TravelReference,
            DepartureEventId = ev.Id
        };
        await _trips.InsertAsync(trip);
        ev.TravelRecordId = trip.Id;
        ev.Status = BorderEventProcessingStatus.Processed;

        if (!await _settings.GetAsync(MaakomSettingNames.CoverageAutoActivation, true))
        {
            ev.ProcessingNotes = "Trip recorded. Automatic coverage activation is disabled by configuration.";
            return null;
        }

        var coverage = await ActivateCoverageAsync(citizen, trip);
        ev.ProcessingNotes = coverage.Status == CitizenCoverageStatus.Active
            ? $"Trip recorded; coverage {coverage.CertificateNumber} activated."
            : $"Trip recorded; coverage pending verification: {coverage.StatusReason}";
        return coverage;
    }

    private async Task<CitizenCoverage?> HandleArrivalAsync(Citizen citizen, BorderCrossingEvent ev)
    {
        ev.Status = BorderEventProcessingStatus.Processed;
        var trip = (await _trips.GetListAsync(t => t.CitizenId == citizen.Id && t.Status == TravelRecordStatus.Abroad))
            .OrderByDescending(t => t.DepartedAt).FirstOrDefault();
        if (trip is null)
        {
            ev.ProcessingNotes = "Arrival recorded without an open trip (no matching departure).";
            return null;
        }

        trip.MarkReturned(ev.OccurredAt, ev.Id);
        await _trips.UpdateAsync(trip);
        ev.TravelRecordId = trip.Id;
        var coverage = await TerminateCoverageForTripAsync(trip, ev.OccurredAt, "Citizen returned to Saudi Arabia.");

        // An ongoing emergency is never abandoned because the coverage period ends.
        var activeCases = await _cases.GetListAsync(c => c.CitizenId == citizen.Id &&
            (c.Status == EmergencyCaseStatus.New || c.Status == EmergencyCaseStatus.Acknowledged ||
             c.Status == EmergencyCaseStatus.Assigned || c.Status == EmergencyCaseStatus.InProgress));
        foreach (var c in activeCases)
        {
            await _workflow.AddTimelineAsync(c, TimelineCatalog.CitizenReturnedToKingdom, CaseVisibility.Partner, ActorScope.System,
                "Border arrival received. The emergency case remains active; the coverage decision recorded for this incident still applies.",
                "تم استلام حدث الوصول. تبقى الحالة الطارئة نشطة، ويظل قرار التغطية المسجل لهذه الحادثة سارياً.");
            await _workflow.PublishChangedAsync(c, "CitizenReturned", CaseVisibility.Partner);
        }

        ev.ProcessingNotes = coverage is null
            ? "Trip closed."
            : $"Trip closed; coverage {coverage.CertificateNumber} ends {coverage.ValidTo:yyyy-MM-dd HH:mm} UTC." + (activeCases.Count > 0 ? $" {activeCases.Count} active case(s) remain open." : "");
        return coverage;
    }

    private async Task ReconcileLateEventAsync(Citizen citizen, BorderCrossingEvent ev, BorderCrossingEvent latest)
    {
        ev.Status = BorderEventProcessingStatus.OutOfOrder;
        if (ev.Direction == BorderCrossingDirection.Departure)
        {
            // A delayed departure that precedes an already processed event: record the historical trip without activating coverage now.
            var nextArrival = (await _events.GetListAsync(e => e.CitizenId == citizen.Id && e.Direction == BorderCrossingDirection.Arrival && e.OccurredAt > ev.OccurredAt))
                .OrderBy(e => e.OccurredAt).FirstOrDefault();
            var trip = new TravelRecord(GuidGenerator.Create(), citizen.Id, ev.CountryCode, ev.OccurredAt, TravelRecordSource.BorderEvent)
            {
                TravelReference = ev.TravelReference,
                DepartureEventId = ev.Id,
                Notes = "Reconstructed from a delayed border event."
            };
            if (nextArrival is not null) trip.MarkReturned(nextArrival.OccurredAt, nextArrival.Id);
            await _trips.InsertAsync(trip);
            ev.TravelRecordId = trip.Id;
            ev.ProcessingNotes = $"Delayed departure (later event at {latest.OccurredAt:u} already processed). Historical trip recorded; coverage state unchanged.";
        }
        else
        {
            ev.ProcessingNotes = $"Delayed arrival (later event at {latest.OccurredAt:u} already processed). Recorded for audit; current travel state unchanged.";
        }
    }

    public async Task<CitizenCoverage> ActivateCoverageAsync(Citizen citizen, TravelRecord trip)
    {
        var policy = (await _policies.GetListAsync(p => p.Status == InsurancePolicyStatus.Active)).OrderBy(p => p.Code).FirstOrDefault();
        var certificate = await _references.NextCertificateAsync();

        if (policy is null)
        {
            var pending = new CitizenCoverage(GuidGenerator.Create(), citizen.Id, Guid.Empty, certificate)
            {
                Status = CitizenCoverageStatus.PendingVerification,
                TravelRecordId = trip.Id,
                DestinationCountryCode = trip.DestinationCountryCode,
                StatusReason = "Missing insurance information: no active programme policy is configured."
            };
            await _coverages.InsertAsync(pending);
            await _notifications.NotifyRoleAsync(NotificationTemplates.IntegrationFailure, MaakomRoles.OperationsSupervisor, null,
                new Dictionary<string, string?> { ["detail"] = "Coverage could not be activated: no active policy configured.", ["caseReference"] = "-" });
            return pending;
        }

        var age = Clock.Now.Year - citizen.DateOfBirth.Year;
        Guid? insurerId = null;
        string? reason = null;
        if (age < policy.MinimumAgeYears)
        {
            reason = $"Beneficiary below the policy minimum age ({policy.MinimumAgeYears}).";
        }
        else
        {
            insurerId = (await AllocateInsurerAsync(citizen.Id))?.Id;
            if (insurerId is null) reason = "Missing insurance information: no active insurer available under the allocation strategy.";
        }

        var coverage = new CitizenCoverage(GuidGenerator.Create(), citizen.Id, policy.Id, certificate);
        DateTime? validTo = policy.TerminationRule == CoverageTerminationRule.FixedDuration ? trip.DepartedAt.AddDays(policy.MaxTripDays) : null;
        coverage.Activate(insurerId, trip.Id, trip.DestinationCountryCode, trip.DepartedAt, validTo, Clock.Now);
        if (reason is not null)
        {
            coverage.Status = CitizenCoverageStatus.PendingVerification;
            coverage.StatusReason = reason;
        }
        await _coverages.InsertAsync(coverage);

        if (coverage.Status == CitizenCoverageStatus.Active)
        {
            var insurer = await _insurers.GetAsync(insurerId!.Value);
            await _notifications.NotifyCitizenAsync(NotificationTemplates.CoverageActivated, citizen.Id, new Dictionary<string, string?>
            {
                ["certificate"] = coverage.CertificateNumber,
                ["country"] = trip.DestinationCountryCode,
                ["insurer"] = insurer.NameEn,
                ["insurerAr"] = insurer.NameAr
            });
            await _outbox.EnqueueAsync(OutboxEventTypes.CoverageActivated, new CoverageActivatedPayload(coverage.Id, citizen.Id, insurer.Code, coverage.CertificateNumber, trip.DestinationCountryCode, coverage.ValidFrom!.Value));
        }

        await _localEvents.PublishAsync(new CoverageChangedEvent { CitizenId = citizen.Id, CoverageId = coverage.Id, Status = coverage.Status.ToString() }, onUnitOfWorkComplete: true);
        return coverage;
    }

    private async Task<CitizenCoverage?> TerminateCoverageForTripAsync(TravelRecord trip, DateTime returnedAt, string reason)
    {
        var coverages = await _coverages.GetListAsync(c => c.TravelRecordId == trip.Id &&
            (c.Status == CitizenCoverageStatus.Active || c.Status == CitizenCoverageStatus.PendingVerification));
        CitizenCoverage? last = null;
        foreach (var cov in coverages)
        {
            var policy = cov.PolicyId == Guid.Empty ? null : await _policies.FindAsync(cov.PolicyId);
            var graceHours = policy?.ReturnGraceHours ?? await _settings.GetAsync(MaakomSettingNames.CoverageReturnGraceHours, 24);
            var end = returnedAt.AddHours(graceHours);
            if (cov.ValidTo.HasValue && cov.ValidTo < end) end = cov.ValidTo.Value;
            cov.Terminate(end, reason, Clock.Now);
            await _coverages.UpdateAsync(cov);
            await _notifications.NotifyCitizenAsync(NotificationTemplates.CoverageEnded, cov.CitizenId, new Dictionary<string, string?>
            {
                ["certificate"] = cov.CertificateNumber,
                ["endDate"] = end.ToString("yyyy-MM-dd HH:mm") + " UTC"
            });
            await _localEvents.PublishAsync(new CoverageChangedEvent { CitizenId = cov.CitizenId, CoverageId = cov.Id, Status = cov.Status.ToString() }, onUnitOfWorkComplete: true);
            last = cov;
        }
        return last;
    }

    /// <summary>Selects the insurer for a new coverage according to the configured allocation strategy.</summary>
    public async Task<InsuranceCompany?> AllocateInsurerAsync(Guid citizenId)
    {
        var active = (await _insurers.GetListAsync(i => i.IsActive)).OrderBy(i => i.Code).ToList();
        if (active.Count == 0) return null;

        var strategyText = await _settings.GetOrNullAsync(MaakomSettingNames.InsurerAllocationStrategy);
        var strategy = Enum.TryParse<InsurerAllocationStrategy>(strategyText, true, out var s) ? s : InsurerAllocationStrategy.WeightedPool;

        switch (strategy)
        {
            case InsurerAllocationStrategy.SingleInsurer:
                var code = await _settings.GetOrNullAsync(MaakomSettingNames.DefaultInsurerCode);
                return active.FirstOrDefault(i => i.Code == code) ?? active[0];

            case InsurerAllocationStrategy.RoundRobin:
                // Deterministic round robin based on the number of coverages issued so far (no shared mutable cursor needed).
                var issued = await _coverages.CountAsync(c => c.InsuranceCompanyId != null);
                return active[(int)(issued % active.Count)];

            default:
                var total = active.Sum(i => Math.Max(0, i.PoolShare));
                if (total <= 0) return active[0];
                // Stable weighted assignment: the same traveller lands with the same pool member.
                var bucket = (int)(StableHash(citizenId) % (uint)total);
                foreach (var insurer in active)
                {
                    bucket -= Math.Max(0, insurer.PoolShare);
                    if (bucket < 0) return insurer;
                }
                return active[^1];
        }
    }

    /// <summary>Evaluates coverage for one incident. A recommendation for the operations officer; it never blocks emergency handling.</summary>
    public async Task<EligibilityDecision> EvaluateForCaseAsync(EmergencyCase c)
    {
        if (c.CitizenId is null)
        {
            return new EligibilityDecision(CoverageVerificationStatus.UnderReview, "Patient not yet identified; coverage cannot be determined.", null, null, null);
        }

        var coverages = await _coverages.GetListAsync(x => x.CitizenId == c.CitizenId);
        var effective = coverages.Where(x => x.IsEffectiveAt(c.ReportedAt)).OrderByDescending(x => x.ValidFrom).FirstOrDefault();
        if (effective is null)
        {
            var pending = coverages.FirstOrDefault(x => x.Status == CitizenCoverageStatus.PendingVerification && x.ValidFrom <= c.ReportedAt);
            if (pending is not null)
            {
                return new EligibilityDecision(CoverageVerificationStatus.UnderReview, $"Coverage {pending.CertificateNumber} is pending verification: {pending.StatusReason}", pending, null, null);
            }
            return new EligibilityDecision(CoverageVerificationStatus.Ineligible,
                "No active programme coverage at the time of the emergency (no recorded departure from Saudi Arabia).", null, null, null);
        }

        var policy = await _policies.FindAsync(effective.PolicyId, includeDetails: true);
        var insurer = effective.InsuranceCompanyId.HasValue ? await _insurers.FindAsync(effective.InsuranceCompanyId.Value) : null;
        var exclusion = policy?.Exclusions.FirstOrDefault(e => e.ExcludedCategory == c.Category);
        if (exclusion is not null)
        {
            return new EligibilityDecision(CoverageVerificationStatus.Ineligible, $"Emergency category falls under exclusion '{exclusion.NameEn}'.", effective, policy, insurer);
        }

        return new EligibilityDecision(CoverageVerificationStatus.Eligible,
            $"Active coverage {effective.CertificateNumber} under policy {policy?.Code} with {insurer?.NameEn ?? "unallocated insurer"}.", effective, policy, insurer);
    }

    private static uint StableHash(Guid id)
    {
        var bytes = id.ToByteArray();
        uint hash = 2166136261;
        foreach (var b in bytes) hash = (hash ^ b) * 16777619;
        return hash;
    }
}

public sealed record CoverageActivatedPayload(Guid CoverageId, Guid CitizenId, string InsurerCode, string CertificateNumber, string CountryCode, DateTime ValidFrom);
