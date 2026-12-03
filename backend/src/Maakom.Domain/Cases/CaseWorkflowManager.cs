using Maakom.Common;
using Maakom.Events;
using Maakom.Security;
using Maakom.Sla;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.EventBus.Local;

namespace Maakom.Cases;

/// <summary>
/// Coordinates every change to an emergency case: validates the transition on the aggregate, records the transition history
/// (actor, timestamp, reason, correlation id), writes timeline entries, drives SLA clocks and publishes post-commit events.
/// </summary>
public class CaseWorkflowManager : DomainService
{
    private readonly IRepository<StateTransition, Guid> _transitions;
    private readonly IRepository<CaseTimelineEvent, Guid> _timeline;
    private readonly IRepository<EmergencyCase, Guid> _cases;
    private readonly IRequestContext _request;
    private readonly ILocalEventBus _localEvents;
    private readonly SlaManager _sla;

    public CaseWorkflowManager(
        IRepository<StateTransition, Guid> transitions,
        IRepository<CaseTimelineEvent, Guid> timeline,
        IRepository<EmergencyCase, Guid> cases,
        IRequestContext request,
        ILocalEventBus localEvents,
        SlaManager sla)
    {
        _transitions = transitions;
        _timeline = timeline;
        _cases = cases;
        _request = request;
        _localEvents = localEvents;
        _sla = sla;
    }

    /// <summary>Records a state change already applied to the aggregate.</summary>
    public async Task RecordTransitionAsync(EmergencyCase c, StateChange change, string? reason, ActorScope actor)
    {
        var t = new StateTransition(GuidGenerator.Create(), c.Id, change, reason, Clock.Now)
        {
            ActorUserId = actor.UserId,
            ActorName = actor.Name,
            ActorOrganizationId = actor.OrganizationId,
            CorrelationId = _request.CorrelationId
        };
        await _transitions.InsertAsync(t);
    }

    public async Task<CaseTimelineEvent> AddTimelineAsync(EmergencyCase c, string eventType, CaseVisibility visibility, ActorScope actor,
        string? descriptionEn = null, string? descriptionAr = null, DateTime? at = null)
    {
        var (en, ar) = TimelineCatalog.TitleFor(eventType);
        var e = new CaseTimelineEvent(GuidGenerator.Create(), c.Id, eventType, visibility, en, ar, at ?? Clock.Now)
        {
            DescriptionEn = descriptionEn,
            DescriptionAr = descriptionAr ?? descriptionEn,
            ActorUserId = actor.UserId,
            ActorName = ReferenceEquals(actor, ActorScope.System) ? null : actor.Name,
            ActorOrganizationId = actor.OrganizationId,
            CorrelationId = _request.CorrelationId
        };
        await _timeline.InsertAsync(e);

        // Any update visible to the citizen satisfies the recurring "case update" obligations.
        if (visibility == CaseVisibility.Citizen && c.IsActive && !ReferenceEquals(actor, ActorScope.System) && eventType != TimelineCatalog.RequestReceived)
        {
            c.RecordCitizenUpdate(e.OccurredAt);
            await _sla.MeetAsync(c, SlaAction.CriticalCaseUpdate, e.OccurredAt);
            await _sla.MeetAsync(c, SlaAction.RegularCaseUpdate, e.OccurredAt);
        }
        return e;
    }

    /// <summary>Applies a transition on the case lifecycle and performs the related SLA bookkeeping.</summary>
    public async Task<StateChange> ChangeCaseStatusAsync(EmergencyCase c, EmergencyCaseStatus to, string? reason, ActorScope actor)
    {
        var at = Clock.Now;
        var change = c.ChangeStatus(to, at);
        await RecordTransitionAsync(c, change, reason, actor);

        switch (to)
        {
            case EmergencyCaseStatus.Acknowledged:
            case EmergencyCaseStatus.Assigned:
                await _sla.MeetAsync(c, SlaAction.CriticalAcknowledgement, at);
                await _sla.MeetAsync(c, SlaAction.Acknowledgement, at);
                if (to == EmergencyCaseStatus.Assigned) await _sla.StartUpdateObligationsAsync(c, at);
                break;
            case EmergencyCaseStatus.InProgress when change.From is nameof(EmergencyCaseStatus.Resolved) or nameof(EmergencyCaseStatus.Closed):
                await _sla.StartUpdateObligationsAsync(c, at);
                break;
            case EmergencyCaseStatus.Resolved:
            case EmergencyCaseStatus.Closed:
            case EmergencyCaseStatus.Cancelled:
                await _sla.CancelAllAsync(c.Id, keepEvacuation: to == EmergencyCaseStatus.Resolved);
                break;
        }
        return change;
    }

    /// <summary>Moves an assigned case into "in progress" on the first operational action.</summary>
    public async Task EnsureInProgressAsync(EmergencyCase c, ActorScope actor)
    {
        if (c.Status == EmergencyCaseStatus.Assigned)
        {
            await ChangeCaseStatusAsync(c, EmergencyCaseStatus.InProgress, "First operational action", actor);
        }
    }

    public async Task SaveAsync(EmergencyCase c, string changeType, CaseVisibility visibility = CaseVisibility.Citizen, bool isNew = false)
    {
        if (isNew) await _cases.InsertAsync(c, autoSave: true);
        else await _cases.UpdateAsync(c, autoSave: true);
        await PublishChangedAsync(c, changeType, visibility, isNew);
    }

    public Task PublishChangedAsync(EmergencyCase c, string changeType, CaseVisibility visibility = CaseVisibility.Citizen, bool isNew = false) =>
        _localEvents.PublishAsync(new CaseChangedEvent
        {
            CaseId = c.Id,
            ReferenceNumber = c.ReferenceNumber,
            ChangeType = changeType,
            IsNewCase = isNew,
            CitizenId = c.CitizenId,
            InsuranceCompanyId = c.ReferralStatus != InsuranceReferralStatus.NotReferred ? c.InsuranceCompanyId : null,
            AssistanceOrganizationId = c.AssistanceProviderId,
            EmbassyOrganizationId = c.EmbassyOrganizationId,
            ReportedByOrganizationId = c.ReportedByOrganizationId,
            CountryCode = c.CountryCode,
            Status = c.Status,
            Priority = c.Priority,
            Visibility = visibility,
            OccurredAt = Clock.Now
        }, onUnitOfWorkComplete: true);
}
