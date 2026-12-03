using Maakom.Audit;
using Maakom.Citizens;
using Maakom.Organizations;
using Maakom.Permissions;
using Maakom.Reference;
using Maakom.Sla;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;

namespace Maakom.Cases;

/// <summary>Emergency case intake and queries. Every query is filtered by the caller's resource scope.</summary>
[Authorize]
public class CaseAppService : MaakomAppService
{
    private readonly CaseIntakeService _intake;
    private readonly CaseViewBuilder _views;
    private readonly IRepository<CaseTimelineEvent, Guid> _timeline;
    private readonly IRepository<StateTransition, Guid> _transitions;
    private readonly IRepository<CaseNote, Guid> _notes;
    private readonly IRepository<AuditTrailEntry, Guid> _auditEntries;
    private readonly IRepository<SlaInstance, Guid> _sla;
    private readonly IRepository<Country, string> _countries;
    private readonly IRepository<Citizen, Guid> _citizens;
    private readonly IIdentityUserRepository _users;

    public CaseAppService(
        CaseIntakeService intake,
        CaseViewBuilder views,
        IRepository<CaseTimelineEvent, Guid> timeline,
        IRepository<StateTransition, Guid> transitions,
        IRepository<CaseNote, Guid> notes,
        IRepository<AuditTrailEntry, Guid> auditEntries,
        IRepository<SlaInstance, Guid> sla,
        IRepository<Country, string> countries,
        IRepository<Citizen, Guid> citizens,
        IIdentityUserRepository users)
    {
        _intake = intake;
        _views = views;
        _timeline = timeline;
        _transitions = transitions;
        _notes = notes;
        _auditEntries = auditEntries;
        _sla = sla;
        _countries = countries;
        _citizens = citizens;
        _users = users;
    }

    /// <summary>Citizen emergency request (SOS). Idempotent on ClientRequestId; never blocked by coverage status.</summary>
    [Authorize(MaakomPermissions.Citizen.Sos)]
    public async Task<SosResultDto> CreateSosAsync(CreateSosInput input)
    {
        var actor = await GetActorAsync();
        if (!actor.IsCitizen) throw new BusinessException(MaakomErrorCodes.CitizenProfileMissing);

        var result = await _intake.CreateAsync(new IntakeRequest
        {
            Source = input.ViaWeb ? CaseSource.WebSos : CaseSource.MobileSos,
            ClientRequestId = input.ClientRequestId,
            ClientSubmittedAt = input.ClientSubmittedAt,
            CitizenId = actor.CitizenId,
            DependentId = input.DependentId,
            Category = input.Category,
            LifeThreatening = input.IsLifeThreatening,
            Description = input.Description,
            CountryCode = input.CountryCode,
            City = input.City,
            LocationText = input.ManualLocation,
            Latitude = input.Latitude,
            Longitude = input.Longitude,
            Accuracy = input.AccuracyMeters,
            LocationSource = input.Latitude.HasValue ? CaseLocationSource.Gps : CaseLocationSource.Manual,
            HospitalName = input.HospitalName,
            AlternativePhone = input.AlternativePhone
        }, actor);

        return await ToSosResultAsync(result.Case, result.WasDuplicate);
    }

    internal async Task<SosResultDto> ToSosResultAsync(EmergencyCase c, bool duplicate)
    {
        var country = await _countries.FindAsync(c.CountryCode);
        var number = country?.EmergencyNumber ?? "112";
        return new SosResultDto
        {
            CaseId = c.Id,
            ReferenceNumber = c.ReferenceNumber,
            WasDuplicateSubmission = duplicate,
            PersistedAt = c.CreationTime,
            Status = c.Status,
            LocalEmergencyNumber = number,
            GuidanceEn = $"Your request {c.ReferenceNumber} was received by the {Options.GetBrand().NameEn} operations centre. {Options.GetBrand().NameEn} does not dispatch ambulances: if your life is in danger call local emergency services on {number} now.",
            GuidanceAr = $"تم استلام طلبك {c.ReferenceNumber} في مركز عمليات معكم. منصة معكم لا ترسل سيارات الإسعاف: إذا كانت حياتك في خطر اتصل الآن بخدمات الطوارئ المحلية على الرقم {number}."
        };
    }

    /// <summary>Manual case registration by the operations centre or an embassy (incl. unconscious / unidentified patients).</summary>
    public async Task<CaseDetailDto> CreateAsync(CreateCaseInput input)
    {
        var actor = await GetActorAsync();
        var isEmbassy = actor.IsEmbassy;
        if (isEmbassy) await AuthorizationService.CheckAsync(MaakomPermissions.Embassy.CreateCase);
        else await AuthorizationService.CheckAsync(MaakomPermissions.Cases.Create);

        var country = input.CountryCode.ToUpperInvariant();
        if (isEmbassy && !actor.JurisdictionCountries.Contains(country))
        {
            Forbid("The country is outside your embassy's jurisdiction.");
        }

        Guid? citizenId = input.CitizenId;
        if (citizenId is null && !string.IsNullOrWhiteSpace(input.NationalId))
        {
            citizenId = (await _citizens.FirstOrDefaultAsync(c => c.NationalId == input.NationalId))?.Id;
        }

        var result = await _intake.CreateAsync(new IntakeRequest
        {
            Source = isEmbassy ? CaseSource.Embassy : CaseSource.OperationsManual,
            ClientRequestId = input.ClientRequestId,
            CitizenId = citizenId,
            PatientName = input.PatientName,
            IsUnidentified = input.IsUnidentified || citizenId is null,
            Unconscious = input.PatientUnconscious,
            UnidentifiedDescription = input.UnidentifiedDescription,
            PassportNumber = input.PassportNumber,
            Category = input.Category,
            Priority = input.Priority,
            Description = input.Description,
            CountryCode = country,
            City = input.City,
            LocationText = input.LocationText,
            Latitude = input.Latitude,
            Longitude = input.Longitude,
            LocationSource = isEmbassy ? CaseLocationSource.Embassy : CaseLocationSource.Operations,
            HospitalId = input.HospitalId,
            HospitalName = input.HospitalName,
            AlternativePhone = input.ContactPhone,
            ReportedByOrganizationId = actor.OrganizationId,
            EmbassyOrganizationId = isEmbassy ? actor.OrganizationId : null
        }, actor);

        return await _views.BuildDetailAsync(result.Case, actor);
    }

    [Authorize(MaakomPermissions.Cases.Default)]
    public async Task<PagedResultDto<CaseSummaryDto>> GetListAsync(CaseListInput input)
    {
        var actor = await GetActorAsync();
        var query = AccessPolicy.Filter(await CaseRepository.GetQueryableAsync(), actor);

        if (!string.IsNullOrWhiteSpace(input.Filter))
        {
            var f = input.Filter.Trim();
            query = query.Where(c => c.ReferenceNumber.Contains(f) || c.PatientDisplayName.ToLower().Contains(f.ToLower())
                                     || (c.City != null && c.City.ToLower().Contains(f.ToLower())));
        }
        switch (input.Scope)
        {
            case "active":
                query = query.Where(c => c.Status == EmergencyCaseStatus.New || c.Status == EmergencyCaseStatus.Acknowledged ||
                                         c.Status == EmergencyCaseStatus.Assigned || c.Status == EmergencyCaseStatus.InProgress);
                break;
            case "closed":
                query = query.Where(c => c.Status == EmergencyCaseStatus.Resolved || c.Status == EmergencyCaseStatus.Closed || c.Status == EmergencyCaseStatus.Cancelled);
                break;
        }
        if (input.Status.HasValue) query = query.Where(c => c.Status == input.Status);
        if (input.Priority.HasValue) query = query.Where(c => c.Priority == input.Priority);
        if (!string.IsNullOrWhiteSpace(input.CountryCode)) query = query.Where(c => c.CountryCode == input.CountryCode.ToUpper());
        if (input.InsuranceCompanyId.HasValue) query = query.Where(c => c.InsuranceCompanyId == input.InsuranceCompanyId);
        if (input.CoverageStatus.HasValue) query = query.Where(c => c.CoverageStatus == input.CoverageStatus);
        if (input.ReferralStatus.HasValue) query = query.Where(c => c.ReferralStatus == input.ReferralStatus);
        if (input.GopStatus.HasValue) query = query.Where(c => c.GopStatus == input.GopStatus);
        if (input.EvacuationStatus.HasValue) query = query.Where(c => c.EvacuationStatus == input.EvacuationStatus);
        if (input.EvacuationActive == true)
        {
            query = query.Where(c => c.EvacuationStatus == EvacuationStatus.Requested || c.EvacuationStatus == EvacuationStatus.MedicalReview ||
                                     c.EvacuationStatus == EvacuationStatus.Approved || c.EvacuationStatus == EvacuationStatus.Scheduled ||
                                     c.EvacuationStatus == EvacuationStatus.InTransit || c.EvacuationStatus == EvacuationStatus.Arrived);
        }
        if (input.AssignedToMe == true) query = query.Where(c => c.AssignedOfficerId == actor.UserId);
        if (input.Unassigned == true) query = query.Where(c => c.AssignedOfficerId == null);
        if (input.From.HasValue) query = query.Where(c => c.ReportedAt >= input.From.Value.ToUniversalTime());
        if (input.To.HasValue) query = query.Where(c => c.ReportedAt <= input.To.Value.ToUniversalTime());
        if (input.SlaBreached == true)
        {
            var slaQuery = await _sla.GetQueryableAsync();
            query = query.Where(c => slaQuery.Any(s => s.CaseId == c.Id && s.Status == SlaInstanceStatus.Breached));
        }

        var total = await AsyncExecuter.CountAsync(query);
        query = input.Sorting switch
        {
            "priority" => query.OrderByDescending(c => c.Priority).ThenByDescending(c => c.ReportedAt),
            "reportedAt" => query.OrderBy(c => c.ReportedAt),
            "updated" => query.OrderByDescending(c => c.LastModificationTime ?? c.CreationTime),
            _ => query.OrderBy(c => c.Status == EmergencyCaseStatus.New ? 0 : 1).ThenByDescending(c => c.Priority).ThenByDescending(c => c.ReportedAt)
        };
        var page = await AsyncExecuter.ToListAsync(query.Skip(input.SkipCount).Take(Math.Min(input.MaxResultCount, 500)));
        return new PagedResultDto<CaseSummaryDto>(total, await _views.BuildSummariesAsync(page));
    }

    [Authorize(MaakomPermissions.Cases.Default)]
    public async Task<CaseDetailDto> GetAsync(Guid id)
    {
        var (c, actor) = await GetVisibleCaseAsync(id);
        return await _views.BuildDetailAsync(c, actor);
    }

    /// <summary>Case timeline filtered to the caller's visibility (internal entries never reach citizens or partners).</summary>
    [Authorize(MaakomPermissions.Cases.Default)]
    public async Task<List<TimelineEventDto>> GetTimelineAsync(Guid id)
    {
        var (c, actor) = await GetVisibleCaseAsync(id);
        var max = AccessPolicy.MaxVisibility(actor);
        var items = await _timeline.GetListAsync(t => t.CaseId == c.Id && t.Visibility <= max);
        return items.OrderBy(t => t.OccurredAt).Select(t => new TimelineEventDto
        {
            Id = t.Id,
            EventType = t.EventType,
            Visibility = t.Visibility,
            TitleEn = t.TitleEn,
            TitleAr = t.TitleAr,
            DescriptionEn = t.DescriptionEn,
            DescriptionAr = t.DescriptionAr,
            OccurredAt = t.OccurredAt,
            ActorName = actor.IsCitizen && t.ActorOrganizationId is not null ? null : t.ActorName
        }).ToList();
    }

    [Authorize(MaakomPermissions.Cases.ViewInternal)]
    public async Task<List<StateTransitionDto>> GetTransitionsAsync(Guid id)
    {
        var (c, actor) = await GetVisibleCaseAsync(id);
        if (!actor.SeesAllCases) Forbid();
        return (await _transitions.GetListAsync(t => t.CaseId == c.Id)).OrderBy(t => t.OccurredAt).Select(t => new StateTransitionDto
        {
            Id = t.Id, Machine = t.Machine, FromState = t.FromState, ToState = t.ToState, Reason = t.Reason,
            ActorName = t.ActorName, OccurredAt = t.OccurredAt, CorrelationId = t.CorrelationId
        }).ToList();
    }

    [Authorize(MaakomPermissions.Cases.Default)]
    public async Task<List<CaseNoteDto>> GetNotesAsync(Guid id)
    {
        var (c, actor) = await GetVisibleCaseAsync(id);
        var max = AccessPolicy.MaxVisibility(actor);
        return (await _notes.GetListAsync(n => n.CaseId == c.Id && n.Visibility <= max)).OrderByDescending(n => n.CreationTime)
            .Select(n => new CaseNoteDto { Id = n.Id, Text = n.Text, Visibility = n.Visibility, AuthorName = n.AuthorName, CreationTime = n.CreationTime })
            .ToList();
    }

    [Authorize(MaakomPermissions.Cases.ViewAudit)]
    public async Task<List<AuditEntryDto>> GetAuditAsync(Guid id)
    {
        var (c, _) = await GetVisibleCaseAsync(id);
        return (await _auditEntries.GetListAsync(a => a.CaseId == c.Id)).OrderByDescending(a => a.OccurredAt).Select(MapAudit).ToList();
    }

    public static AuditEntryDto MapAudit(AuditTrailEntry a) => new()
    {
        Id = a.Id, OccurredAt = a.OccurredAt, ActorName = a.ActorName, ActorRoles = a.ActorRoles, Action = a.Action,
        EntityType = a.EntityType, EntityId = a.EntityId, CaseId = a.CaseId, Details = a.Details, Reason = a.Reason,
        ClientIp = a.ClientIp, CorrelationId = a.CorrelationId, Succeeded = a.Succeeded
    };

    /// <summary>Operations officers available for assignment, with their current active workload.</summary>
    [Authorize(MaakomPermissions.Cases.Assign)]
    public async Task<List<OfficerDto>> GetOfficersAsync()
    {
        var result = new List<OfficerDto>();
        foreach (var role in new[] { MaakomRoles.OperationsOfficer, MaakomRoles.OperationsSupervisor, MaakomRoles.MedicalEvacuationCoordinator })
        {
            var users = await _users.GetListByNormalizedRoleNameAsync(role.ToUpperInvariant());
            foreach (var u in users.Where(u => u.IsActive && result.All(r => r.UserId != u.Id)))
            {
                var active = await CaseRepository.CountAsync(c => c.AssignedOfficerId == u.Id &&
                    (c.Status == EmergencyCaseStatus.Assigned || c.Status == EmergencyCaseStatus.InProgress));
                result.Add(new OfficerDto { UserId = u.Id, Name = $"{u.Name} {u.Surname}".Trim(), UserName = u.UserName, Role = role, ActiveCases = active });
            }
        }
        return result.OrderBy(r => r.ActiveCases).ThenBy(r => r.Name).ToList();
    }

    /// <summary>Other cases for the same patient (duplicate review).</summary>
    [Authorize(MaakomPermissions.Cases.ViewInternal)]
    public async Task<List<CaseSummaryDto>> GetRelatedAsync(Guid id)
    {
        var (c, actor) = await GetVisibleCaseAsync(id);
        if (c.CitizenId is null) return new();
        var query = AccessPolicy.Filter(await CaseRepository.GetQueryableAsync(), actor).Where(x => x.CitizenId == c.CitizenId && x.Id != c.Id);
        var list = await AsyncExecuter.ToListAsync(query.OrderByDescending(x => x.ReportedAt).Take(20));
        return await _views.BuildSummariesAsync(list);
    }
}
