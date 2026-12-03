using Maakom.Citizens;
using Maakom.Common;
using Maakom.Hospitals;
using Maakom.Insurance;
using Maakom.Notifications;
using Maakom.Reference;
using Maakom.Security;
using Maakom.Sla;
using Maakom.Travel;
using Microsoft.Extensions.Logging;
using Volo.Abp.DependencyInjection;
using Volo.Abp.DistributedLocking;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace Maakom.Cases;

public sealed class IntakeRequest
{
    public CaseSource Source { get; init; }
    public string? ClientRequestId { get; init; }
    public DateTime? ClientSubmittedAt { get; init; }
    public Guid? CitizenId { get; init; }
    public Guid? DependentId { get; init; }
    public string? PatientName { get; init; }
    public bool IsUnidentified { get; init; }
    public bool Unconscious { get; init; }
    public string? UnidentifiedDescription { get; init; }
    public string? PassportNumber { get; init; }
    public EmergencyCategory Category { get; init; }
    public CasePriority? Priority { get; init; }
    public bool LifeThreatening { get; init; }
    public string? Description { get; init; }
    public string? CountryCode { get; init; }
    public string? City { get; init; }
    public string? LocationText { get; init; }
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public double? Accuracy { get; init; }
    public CaseLocationSource LocationSource { get; init; } = CaseLocationSource.Gps;
    public Guid? HospitalId { get; init; }
    public string? HospitalName { get; init; }
    public string? AlternativePhone { get; init; }
    public Guid? ReportedByOrganizationId { get; init; }
    public Guid? EmbassyOrganizationId { get; init; }
}

public sealed record IntakeResult(EmergencyCase Case, bool WasDuplicate);

/// <summary>
/// Single entry point for every new emergency case (mobile/web SOS, embassy, operations, confirmed crash, simulator).
/// Guarantees idempotency (lock + unique index), persists the case in its own committed transaction, starts SLA clocks,
/// writes the timeline and notifies the operations centre in real time.
/// </summary>
public class CaseIntakeService : ITransientDependency
{
    private readonly IRepository<EmergencyCase, Guid> _cases;
    private readonly IRepository<Citizen, Guid> _citizens;
    private readonly IRepository<Dependent, Guid> _dependents;
    private readonly IRepository<Country, string> _countries;
    private readonly IRepository<TravelRecord, Guid> _trips;
    private readonly IRepository<CitizenCoverage, Guid> _coverages;
    private readonly IRepository<CaseLocation, Guid> _locations;
    private readonly IRepository<Hospital, Guid> _hospitals;
    private readonly IRepository<HospitalAdmission, Guid> _admissions;
    private readonly IRepository<Organizations.Jurisdiction, Guid> _jurisdictions;
    private readonly CaseWorkflowManager _workflow;
    private readonly SlaManager _sla;
    private readonly NotificationManager _notifications;
    private readonly ReferenceGenerator _references;
    private readonly AuditTrail _audit;
    private readonly IAbpDistributedLock _lock;
    private readonly IUnitOfWorkManager _uowManager;
    private readonly IGuidGenerator _guid;
    private readonly IClock _clock;
    private readonly ILogger<CaseIntakeService> _logger;

    public CaseIntakeService(
        IRepository<EmergencyCase, Guid> cases,
        IRepository<Citizen, Guid> citizens,
        IRepository<Dependent, Guid> dependents,
        IRepository<Country, string> countries,
        IRepository<TravelRecord, Guid> trips,
        IRepository<CitizenCoverage, Guid> coverages,
        IRepository<CaseLocation, Guid> locations,
        IRepository<Hospital, Guid> hospitals,
        IRepository<HospitalAdmission, Guid> admissions,
        IRepository<Organizations.Jurisdiction, Guid> jurisdictions,
        CaseWorkflowManager workflow,
        SlaManager sla,
        NotificationManager notifications,
        ReferenceGenerator references,
        AuditTrail audit,
        IAbpDistributedLock distributedLock,
        IUnitOfWorkManager uowManager,
        IGuidGenerator guid,
        IClock clock,
        ILogger<CaseIntakeService> logger)
    {
        _cases = cases;
        _citizens = citizens;
        _dependents = dependents;
        _countries = countries;
        _trips = trips;
        _coverages = coverages;
        _locations = locations;
        _hospitals = hospitals;
        _admissions = admissions;
        _jurisdictions = jurisdictions;
        _workflow = workflow;
        _sla = sla;
        _notifications = notifications;
        _references = references;
        _audit = audit;
        _lock = distributedLock;
        _uowManager = uowManager;
        _guid = guid;
        _clock = clock;
        _logger = logger;
    }

    public static CasePriority DerivePriority(EmergencyCategory category, bool lifeThreatening)
    {
        if (lifeThreatening) return CasePriority.Critical;
        return category switch
        {
            EmergencyCategory.Cardiac or EmergencyCategory.Respiratory or EmergencyCategory.Neurological => CasePriority.Critical,
            EmergencyCategory.Accident or EmergencyCategory.Trauma or EmergencyCategory.Burns or EmergencyCategory.Poisoning or EmergencyCategory.Maternity => CasePriority.High,
            _ => CasePriority.Medium
        };
    }

    public async Task<IntakeResult> CreateAsync(IntakeRequest request, ActorScope actor)
    {
        var lockKey = request.ClientRequestId is null ? null : $"intake:{actor.UserId}:{request.ClientRequestId}";
        await using var handle = lockKey is null ? null : await _lock.TryAcquireAsync(lockKey, TimeSpan.FromSeconds(10));

        if (request.ClientRequestId is not null)
        {
            var existing = await FindExistingAsync(actor.UserId, request.ClientRequestId);
            if (existing is not null) return new IntakeResult(existing, true);
        }

        try
        {
            // Persist and commit in a dedicated transaction: the case is durable before any acknowledgement is returned.
            using var uow = _uowManager.Begin(requiresNew: true, isTransactional: true);
            var created = await CreateCoreAsync(request, actor);
            await uow.CompleteAsync();
            return new IntakeResult(created, false);
        }
        catch (Exception ex) when (request.ClientRequestId is not null && IsUniqueViolation(ex))
        {
            // Concurrent duplicate that slipped past the lock: the unique index wins, return the persisted case.
            _logger.LogWarning(ex, "Duplicate emergency submission detected by unique index");
            using var uow = _uowManager.Begin(requiresNew: true);
            var existing = await FindExistingAsync(actor.UserId, request.ClientRequestId);
            await uow.CompleteAsync();
            if (existing is not null) return new IntakeResult(existing, true);
            throw;
        }
    }

    /// <summary>PostgreSQL unique violation (SQLSTATE 23505), detected without coupling the application layer to EF Core.</summary>
    public static bool IsUniqueViolation(Exception ex)
    {
        for (var e = ex; e is not null; e = e.InnerException)
        {
            if (e.Message.Contains("23505") || e.GetType().Name == "PostgresException" && e.Message.Contains("duplicate key")) return true;
        }
        return false;
    }

    private Task<EmergencyCase?> FindExistingAsync(Guid? userId, string clientRequestId) =>
        _cases.FirstOrDefaultAsync(c => c.ReportedByUserId == userId && c.ClientRequestId == clientRequestId);

    private async Task<EmergencyCase> CreateCoreAsync(IntakeRequest r, ActorScope actor)
    {
        var now = _clock.Now;
        Citizen? citizen = r.CitizenId.HasValue ? await _citizens.FindAsync(r.CitizenId.Value) : null;
        Dependent? dependent = null;
        if (r.DependentId.HasValue && citizen is not null)
        {
            dependent = await _dependents.FirstOrDefaultAsync(d => d.Id == r.DependentId && d.CitizenId == citizen.Id);
        }

        var displayName = dependent?.FullNameEn
                          ?? citizen?.FullNameEn
                          ?? (string.IsNullOrWhiteSpace(r.PatientName) ? "Unidentified patient" : r.PatientName!.Trim());
        var unidentified = citizen is null && r.IsUnidentified || citizen is null && string.IsNullOrWhiteSpace(r.PatientName);
        var country = await ResolveCountryAsync(r, citizen);
        var priority = r.Priority ?? DerivePriority(r.Category, r.LifeThreatening || r.Unconscious);

        var c = new EmergencyCase(_guid.Create(), await _references.NextCaseReferenceAsync(), r.Source, country, displayName, r.Category, priority, now);
        c.SetReporter(actor.UserId, r.ReportedByOrganizationId, r.ClientRequestId, r.ClientSubmittedAt?.ToUniversalTime());
        c.SetPatient(citizen?.Id, dependent?.Id, displayName, unidentified, r.Unconscious);
        c.Description = r.Description?.Trim();
        c.AlternativePhone = r.AlternativePhone;
        c.ReportedHospitalName = r.HospitalName;
        c.PatientPassportNumber = r.PassportNumber;
        c.UnidentifiedDescription = r.UnidentifiedDescription;
        c.SetEmbassy(r.EmbassyOrganizationId);

        // Location: GPS is attached only if the citizen's preference allows; a typed location is always accepted.
        var allowGps = citizen is null || citizen.LocationSharing != LocationSharingPreference.Never || r.Source != CaseSource.MobileSos && r.Source != CaseSource.WebSos;
        var lat = allowGps ? r.Latitude : null;
        var lng = allowGps ? r.Longitude : null;
        c.SetLocation(lat, lng, allowGps ? r.Accuracy : null, r.LocationText, r.City);

        // Snapshot the coverage that is effective at the time of the emergency (eligibility itself is decided later).
        if (citizen is not null)
        {
            var coverage = (await _coverages.GetListAsync(x => x.CitizenId == citizen.Id)).Where(x => x.IsEffectiveAt(now)).OrderByDescending(x => x.ValidFrom).FirstOrDefault();
            c.LinkCoverage(coverage?.Id);
        }

        // Duplicate detection: another active case for the same patient in the last 6 hours.
        if (citizen is not null)
        {
            var since = now.AddHours(-6);
            var dup = (await _cases.GetListAsync(x => x.CitizenId == citizen.Id && x.ReportedAt >= since &&
                (x.Status == EmergencyCaseStatus.New || x.Status == EmergencyCaseStatus.Acknowledged ||
                 x.Status == EmergencyCaseStatus.Assigned || x.Status == EmergencyCaseStatus.InProgress)))
                .OrderByDescending(x => x.ReportedAt).FirstOrDefault();
            if (dup is not null && (dependent is null || dup.DependentId == dependent.Id)) c.PotentialDuplicateOfCaseId = dup.Id;
        }

        Hospital? hospital = r.HospitalId.HasValue ? await _hospitals.FindAsync(r.HospitalId.Value) : null;
        if (hospital is not null)
        {
            c.SetHospital(hospital.Id);
            var change = c.ChangeTreatmentStatus(TreatmentStatus.Admitted);
            await _workflow.RecordTransitionAsync(c, change, "Patient already admitted when the case was registered", actor);
        }

        await _cases.InsertAsync(c, autoSave: true);

        if (lat.HasValue || !string.IsNullOrWhiteSpace(r.LocationText))
        {
            await _locations.InsertAsync(new CaseLocation(_guid.Create(), c.Id, lat, lng, r.Accuracy, r.LocationText, r.LocationSource, now) { ReportedByUserId = actor.UserId });
        }
        if (hospital is not null)
        {
            await _admissions.InsertAsync(new HospitalAdmission(_guid.Create(), c.Id, hospital.Id, now)
            {
                Status = Hospitals.HospitalAdmissionStatus.Admitted, AdmittedAt = now, RespondedAt = now, Notes = "Reported at registration"
            });
        }

        var timelineType = r.Source switch
        {
            CaseSource.Embassy => TimelineCatalog.CaseCreatedByEmbassy,
            CaseSource.OperationsManual => TimelineCatalog.CaseCreatedByOperations,
            CaseSource.CrashDetection => TimelineCatalog.CaseCreatedFromCrash,
            _ => TimelineCatalog.RequestReceived
        };
        await _workflow.AddTimelineAsync(c, timelineType, CaseVisibility.Citizen, actor,
            $"Reference {c.ReferenceNumber}. The National Operations Centre has been alerted.",
            $"الرقم المرجعي {c.ReferenceNumber}. تم تنبيه مركز العمليات الوطني.", now);
        if (timelineType != TimelineCatalog.RequestReceived)
        {
            await _workflow.AddTimelineAsync(c, TimelineCatalog.RequestReceived, CaseVisibility.Citizen, ActorScope.System, at: now);
        }
        if (c.PotentialDuplicateOfCaseId.HasValue)
        {
            await _workflow.AddTimelineAsync(c, TimelineCatalog.PotentialDuplicate, CaseVisibility.Internal, ActorScope.System,
                "Another active case exists for this patient; please review before processing.");
        }

        await _sla.StartForNewCaseAsync(c, now);

        var data = new Dictionary<string, string?>
        {
            ["caseReference"] = c.ReferenceNumber,
            ["country"] = c.CountryCode,
            ["priority"] = c.Priority.ToString(),
            ["patient"] = c.PatientDisplayName
        };
        if (citizen is not null) await _notifications.NotifyCitizenAsync(NotificationTemplates.EmergencyReceived, citizen.Id, data, c.Id, c.ReferenceNumber);
        await _notifications.NotifyRoleAsync(NotificationTemplates.NewEmergencyForOperations, MaakomRoles.OperationsOfficer, null, data, c.Id, c.ReferenceNumber);
        await _notifications.NotifyRoleAsync(NotificationTemplates.NewEmergencyForOperations, MaakomRoles.OperationsSupervisor, null, data, c.Id, c.ReferenceNumber);

        // Embassies with jurisdiction are alerted automatically for critical cases and unconscious patients
        // (they can see every case in their jurisdiction; this is a proactive notification).
        if (c.Priority == CasePriority.Critical || c.PatientUnconscious)
        {
            var embassyOrgs = (await _jurisdictions.GetListAsync(j => j.CountryCode == c.CountryCode)).Select(j => j.OrganizationId).Distinct()
                .Where(org => org != r.ReportedByOrganizationId);
            foreach (var org in embassyOrgs)
            {
                await _notifications.NotifyOrganizationAsync(NotificationTemplates.EmbassyCaseInJurisdiction, org, data, c.Id, c.ReferenceNumber);
            }
        }

        await _audit.LogAsync(actor, "Case.Created", nameof(EmergencyCase), c.Id, c.Id,
            $"source={r.Source}; priority={c.Priority}; country={c.CountryCode}; unidentified={c.IsUnidentified}");
        await _workflow.PublishChangedAsync(c, "Created", CaseVisibility.Citizen, isNew: true);
        return c;
    }

    private async Task<string> ResolveCountryAsync(IntakeRequest r, Citizen? citizen)
    {
        var countries = await _countries.GetListAsync();
        if (!string.IsNullOrWhiteSpace(r.CountryCode) && countries.Any(c => c.Id == r.CountryCode.ToUpperInvariant()))
        {
            return r.CountryCode.ToUpperInvariant();
        }
        if (r.Latitude.HasValue && r.Longitude.HasValue && countries.Count > 0)
        {
            // Nearest country centroid – a coarse demonstration geocoder (no external reverse-geocoding service).
            return countries.OrderBy(c => Math.Pow(c.Latitude - r.Latitude.Value, 2) + Math.Pow((c.Longitude - r.Longitude.Value) * Math.Cos(r.Latitude.Value * Math.PI / 180), 2)).First().Id;
        }
        if (citizen is not null)
        {
            var trip = (await _trips.GetListAsync(t => t.CitizenId == citizen.Id && t.Status == Travel.TravelRecordStatus.Abroad)).OrderByDescending(t => t.DepartedAt).FirstOrDefault();
            if (trip is not null) return trip.DestinationCountryCode;
        }
        return MaakomConsts.HomeCountryCode;
    }
}
