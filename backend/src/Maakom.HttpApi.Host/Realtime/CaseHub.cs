using Maakom.Cases;
using Maakom.Communication;
using Maakom.Events;
using Maakom.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Volo.Abp.AspNetCore.SignalR;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus;

namespace Maakom.Realtime;

/// <summary>
/// Real-time channel (/signalr-hubs/case). Connections join scope groups computed on the server from the caller's
/// organisation, jurisdiction and citizen profile. Messages carry identifiers only; clients re-read data through the
/// authorised API, so no case content is ever pushed to an unauthorised connection.
/// </summary>
[Authorize]
[HubRoute("/signalr-hubs/case")]
public class CaseHub : AbpHub
{
    private readonly ActorScopeProvider _actors;
    private readonly IRepository<EmergencyCase, Guid> _cases;
    private readonly CaseAccessPolicy _policy;

    public CaseHub(ActorScopeProvider actors, IRepository<EmergencyCase, Guid> cases, CaseAccessPolicy policy)
    {
        _actors = actors;
        _cases = cases;
        _policy = policy;
    }

    public override async Task OnConnectedAsync()
    {
        var actor = await _actors.GetAsync();
        foreach (var g in RealtimeGroups.For(actor)) await Groups.AddToGroupAsync(Context.ConnectionId, g);
        await base.OnConnectedAsync();
    }

    /// <summary>Subscribe to typing/viewing presence of one case (authorised).</summary>
    public async Task<bool> JoinCase(Guid caseId)
    {
        var actor = await _actors.GetAsync();
        var c = await _cases.FindAsync(caseId);
        if (c is null || !_policy.CanView(c, actor)) return false;
        await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroups.Case(caseId));
        return true;
    }

    public Task LeaveCase(Guid caseId) => Groups.RemoveFromGroupAsync(Context.ConnectionId, RealtimeGroups.Case(caseId));
}

public static class RealtimeGroups
{
    public const string Operations = "ops";
    public static string User(Guid id) => $"user:{id}";
    public static string Citizen(Guid id) => $"citizen:{id}";
    public static string Insurer(Guid id) => $"insurer:{id}";
    public static string Org(Guid id) => $"org:{id}";
    public static string Country(string cc) => $"country:{cc}";
    public static string Case(Guid id) => $"case:{id}";

    public static IEnumerable<string> For(ActorScope actor)
    {
        if (actor.UserId.HasValue) yield return User(actor.UserId.Value);
        if (actor.SeesAllCases) yield return Operations;
        if (actor.IsCitizen)
        {
            yield return Citizen(actor.CitizenId!.Value);
            foreach (var f in actor.FollowedCitizenIds) yield return Citizen(f);
        }
        if (actor.IsInsurer) yield return Insurer(actor.InsuranceCompanyId!.Value);
        if (actor.IsAssistanceProvider || actor.IsEmbassy) yield return Org(actor.OrganizationId!.Value);
        if (actor.IsEmbassy) foreach (var cc in actor.JurisdictionCountries) yield return Country(cc);
    }
}

/// <summary>Translates committed domain events into SignalR pushes (works across instances via the Redis backplane).</summary>
public class RealtimeEventHandlers :
    Volo.Abp.EventBus.ILocalEventHandler<CaseChangedEvent>,
    Volo.Abp.EventBus.ILocalEventHandler<CaseMessagePostedEvent>,
    Volo.Abp.EventBus.ILocalEventHandler<MessageStatusChangedEvent>,
    Volo.Abp.EventBus.ILocalEventHandler<NotificationCreatedEvent>,
    Volo.Abp.EventBus.ILocalEventHandler<CrashEventRaisedEvent>,
    Volo.Abp.EventBus.ILocalEventHandler<CoverageChangedEvent>,
    Volo.Abp.EventBus.ILocalEventHandler<SlaStatusChangedEvent>,
    ITransientDependency
{
    private readonly IHubContext<CaseHub> _hub;
    private readonly ILogger<RealtimeEventHandlers> _logger;

    public RealtimeEventHandlers(IHubContext<CaseHub> hub, ILogger<RealtimeEventHandlers> logger)
    {
        _hub = hub;
        _logger = logger;
    }

    private async Task SendAsync(IEnumerable<string> groups, string method, object payload)
    {
        try
        {
            await _hub.Clients.Groups(groups.Distinct().ToList()).SendAsync(method, payload);
        }
        catch (Exception ex)
        {
            // Real-time push is best effort; data is always persisted and clients re-sync on reconnect.
            _logger.LogWarning(ex, "SignalR push {Method} failed", method);
        }
    }

    public Task HandleEventAsync(CaseChangedEvent e)
    {
        var groups = new List<string> { RealtimeGroups.Operations };
        if (e.Visibility != CaseVisibility.Internal)
        {
            if (e.InsuranceCompanyId.HasValue) groups.Add(RealtimeGroups.Insurer(e.InsuranceCompanyId.Value));
            if (e.AssistanceOrganizationId.HasValue) groups.Add(RealtimeGroups.Org(e.AssistanceOrganizationId.Value));
            if (e.EmbassyOrganizationId.HasValue) groups.Add(RealtimeGroups.Org(e.EmbassyOrganizationId.Value));
            if (e.ReportedByOrganizationId.HasValue) groups.Add(RealtimeGroups.Org(e.ReportedByOrganizationId.Value));
            groups.Add(RealtimeGroups.Country(e.CountryCode));
        }
        if (e.Visibility == CaseVisibility.Citizen && e.CitizenId.HasValue) groups.Add(RealtimeGroups.Citizen(e.CitizenId.Value));
        return SendAsync(groups, "caseChanged", new
        {
            caseId = e.CaseId, referenceNumber = e.ReferenceNumber, changeType = e.ChangeType, isNew = e.IsNewCase,
            status = e.Status.ToString(), priority = e.Priority.ToString(), countryCode = e.CountryCode, occurredAt = e.OccurredAt
        });
    }

    public Task HandleEventAsync(CaseMessagePostedEvent e)
    {
        var groups = new List<string> { RealtimeGroups.Operations };
        switch (e.ConversationType)
        {
            case ConversationType.CitizenOperations when e.CitizenId.HasValue:
                groups.Add(RealtimeGroups.Citizen(e.CitizenId.Value));
                break;
            case ConversationType.OperationsPartner:
                if (e.InsuranceCompanyId.HasValue) groups.Add(RealtimeGroups.Insurer(e.InsuranceCompanyId.Value));
                if (e.AssistanceOrganizationId.HasValue) groups.Add(RealtimeGroups.Org(e.AssistanceOrganizationId.Value));
                break;
            case ConversationType.OperationsEmbassy:
                if (e.EmbassyOrganizationId.HasValue) groups.Add(RealtimeGroups.Org(e.EmbassyOrganizationId.Value));
                groups.Add(RealtimeGroups.Country(e.CountryCode));
                break;
        }
        return SendAsync(groups, "messagePosted", new { caseId = e.CaseId, conversationId = e.ConversationId, conversationType = e.ConversationType.ToString(), messageId = e.MessageId, senderName = e.SenderName });
    }

    public Task HandleEventAsync(MessageStatusChangedEvent e) =>
        SendAsync([RealtimeGroups.Case(e.CaseId), RealtimeGroups.Operations], "messageStatus", new { caseId = e.CaseId, conversationId = e.ConversationId, messageIds = e.MessageIds, status = e.Status });

    public Task HandleEventAsync(NotificationCreatedEvent e) =>
        SendAsync([RealtimeGroups.User(e.UserId)], "notification", new
        {
            id = e.NotificationId, titleEn = e.TitleEn, titleAr = e.TitleAr, bodyEn = e.BodyEn, bodyAr = e.BodyAr, severity = e.Severity, caseId = e.CaseId, link = e.Link
        });

    public Task HandleEventAsync(CrashEventRaisedEvent e) =>
        SendAsync([RealtimeGroups.Citizen(e.CitizenId)], "crashDetected", new { crashEventId = e.CrashEventId, confirmationDeadline = e.ConfirmationDeadline });

    public Task HandleEventAsync(CoverageChangedEvent e) =>
        SendAsync([RealtimeGroups.Citizen(e.CitizenId)], "coverageChanged", new { coverageId = e.CoverageId, status = e.Status });

    public Task HandleEventAsync(SlaStatusChangedEvent e) =>
        SendAsync([RealtimeGroups.Operations], "slaChanged", new { caseId = e.CaseId, referenceNumber = e.ReferenceNumber, policyCode = e.PolicyCode, status = e.Status });
}
