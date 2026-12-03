using Maakom.Citizens;
using Microsoft.Extensions.Logging;
using Maakom.Common;
using Maakom.Events;
using Maakom.Organizations;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.EventBus.Local;
using Volo.Abp.Identity;

namespace Maakom.Notifications;

/// <summary>
/// Central notification module: renders bilingual templates, stores in-app notifications, queues external deliveries
/// (push / SMS / WhatsApp / email) for the provider adapters and publishes real-time events after commit.
/// </summary>
public class NotificationManager : DomainService
{
    private readonly IRepository<NotificationTemplate, Guid> _templates;
    private readonly IRepository<Notification, Guid> _notifications;
    private readonly IRepository<NotificationDelivery, Guid> _deliveries;
    private readonly IRepository<Citizen, Guid> _citizens;
    private readonly IRepository<Dependent, Guid> _dependents;
    private readonly IRepository<CitizenDevice, Guid> _devices;
    private readonly IRepository<OrganizationMember, Guid> _members;
    private readonly IIdentityUserRepository _users;
    private readonly ILocalEventBus _localEvents;

    public NotificationManager(
        IRepository<NotificationTemplate, Guid> templates,
        IRepository<Notification, Guid> notifications,
        IRepository<NotificationDelivery, Guid> deliveries,
        IRepository<Citizen, Guid> citizens,
        IRepository<Dependent, Guid> dependents,
        IRepository<CitizenDevice, Guid> devices,
        IRepository<OrganizationMember, Guid> members,
        IIdentityUserRepository users,
        ILocalEventBus localEvents)
    {
        _templates = templates;
        _notifications = notifications;
        _deliveries = deliveries;
        _citizens = citizens;
        _dependents = dependents;
        _devices = devices;
        _members = members;
        _users = users;
        _localEvents = localEvents;
    }

    public static string Render(string template, IReadOnlyDictionary<string, string?> data)
    {
        var result = template;
        foreach (var (key, value) in data)
        {
            result = result.Replace("{{" + key + "}}", value ?? "");
        }
        return result;
    }

    /// <summary>Notifies the citizen who owns a case plus family members they explicitly authorised to follow it.</summary>
    public async Task NotifyCitizenAsync(string templateCode, Guid citizenId, IReadOnlyDictionary<string, string?> data, Guid? caseId = null, string? caseReference = null)
    {
        var citizen = await _citizens.FindAsync(citizenId);
        if (citizen?.UserId is null) return;

        var recipients = new List<(Guid UserId, string Lang, string? Phone, string? Email, Guid CitizenId)>
        {
            (citizen.UserId.Value, citizen.PreferredLanguage, citizen.PhoneNumber, citizen.Email, citizen.Id)
        };

        var followers = await _dependents.GetListAsync(d => d.CitizenId == citizenId && d.CanFollowCases && d.LinkedCitizenId != null);
        foreach (var f in followers)
        {
            var linked = await _citizens.FindAsync(f.LinkedCitizenId!.Value);
            if (linked?.UserId is not null)
            {
                recipients.Add((linked.UserId.Value, linked.PreferredLanguage, linked.PhoneNumber, linked.Email, linked.Id));
            }
        }

        var template = await GetTemplateAsync(templateCode);
        if (template is null) return;
        foreach (var r in recipients)
        {
            var link = caseId.HasValue ? $"/cases/{caseId}" : null;
            var n = await CreateInAppAsync(template, r.UserId, data, caseId, caseReference, link);
            var devices = await _devices.GetListAsync(d => d.CitizenId == r.CitizenId);
            await QueueExternalAsync(template, n, r.UserId, r.Lang, r.Phone, r.Email, devices, data, caseId);
        }
    }

    public async Task NotifyUsersAsync(string templateCode, IEnumerable<Guid> userIds, IReadOnlyDictionary<string, string?> data,
        Guid? caseId = null, string? caseReference = null, string? link = null)
    {
        var template = await GetTemplateAsync(templateCode);
        if (template is null) return;
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0) return;
        var users = await _users.GetListByIdsAsync(ids);
        foreach (var u in users.Where(u => u.IsActive))
        {
            var n = await CreateInAppAsync(template, u.Id, data, caseId, caseReference, link ?? (caseId.HasValue ? $"/cases/{caseId}" : null));
            await QueueExternalAsync(template, n, u.Id, "en", u.PhoneNumber, u.Email, Array.Empty<CitizenDevice>(), data, caseId);
        }
    }

    /// <summary>Notifies every active user holding <paramref name="role"/>; optionally restricted to members of one organisation.</summary>
    public async Task NotifyRoleAsync(string templateCode, string role, Guid? organizationId, IReadOnlyDictionary<string, string?> data,
        Guid? caseId = null, string? caseReference = null)
    {
        var users = await _users.GetListByNormalizedRoleNameAsync(role.ToUpperInvariant());
        var ids = users.Select(u => u.Id).ToList();
        if (organizationId.HasValue)
        {
            var orgMembers = (await _members.GetListAsync(m => m.OrganizationId == organizationId.Value)).Select(m => m.UserId).ToHashSet();
            ids = ids.Where(orgMembers.Contains).ToList();
        }
        await NotifyUsersAsync(templateCode, ids, data, caseId, caseReference);
    }

    public async Task NotifyOrganizationAsync(string templateCode, Guid organizationId, IReadOnlyDictionary<string, string?> data,
        Guid? caseId = null, string? caseReference = null)
    {
        var ids = (await _members.GetListAsync(m => m.OrganizationId == organizationId)).Select(m => m.UserId);
        await NotifyUsersAsync(templateCode, ids, data, caseId, caseReference);
    }

    private async Task<NotificationTemplate?> GetTemplateAsync(string code)
    {
        var t = await _templates.FirstOrDefaultAsync(x => x.Code == code && x.IsActive);
        if (t is null) Logger.LogWarning("Notification template {Template} not found or inactive", code);
        return t;
    }

    private async Task<Notification> CreateInAppAsync(NotificationTemplate t, Guid userId, IReadOnlyDictionary<string, string?> data, Guid? caseId, string? caseRef, string? link)
    {
        var n = new Notification(GuidGenerator.Create(), userId, t.Code, Clock.Now)
        {
            TitleEn = Render(t.TitleEn, data),
            TitleAr = Render(t.TitleAr, data),
            BodyEn = Render(t.BodyEn, data),
            BodyAr = Render(t.BodyAr, data),
            CaseId = caseId,
            CaseReference = caseRef,
            Link = link,
            Severity = t.Severity
        };
        await _notifications.InsertAsync(n);
        await _localEvents.PublishAsync(new NotificationCreatedEvent
        {
            UserId = userId,
            NotificationId = n.Id,
            TitleEn = n.TitleEn,
            TitleAr = n.TitleAr,
            BodyEn = n.BodyEn,
            BodyAr = n.BodyAr,
            Severity = n.Severity,
            CaseId = caseId,
            Link = link
        }, onUnitOfWorkComplete: true);
        return n;
    }

    private async Task QueueExternalAsync(NotificationTemplate t, Notification n, Guid userId, string lang, string? phone, string? email,
        IReadOnlyCollection<CitizenDevice> devices, IReadOnlyDictionary<string, string?> data, Guid? caseId)
    {
        var channels = t.ExternalChannels.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(c => Enum.TryParse<NotificationChannel>(c, true, out var ch) ? ch : (NotificationChannel?)null)
            .Where(c => c.HasValue).Select(c => c!.Value).Distinct();

        var title = lang == "ar" ? n.TitleAr : n.TitleEn;
        var body = lang == "ar" ? n.BodyAr : n.BodyEn;

        foreach (var channel in channels)
        {
            switch (channel)
            {
                case NotificationChannel.Sms when !string.IsNullOrWhiteSpace(phone):
                case NotificationChannel.WhatsApp when !string.IsNullOrWhiteSpace(phone):
                    await AddDeliveryAsync(channel, phone!, Masking.MaskPhone(phone), null, $"{title}: {body}");
                    break;
                case NotificationChannel.Email when !string.IsNullOrWhiteSpace(email):
                    await AddDeliveryAsync(channel, email!, Masking.MaskEmail(email), title, body);
                    break;
                case NotificationChannel.Push:
                    var targets = devices.Where(d => !string.IsNullOrWhiteSpace(d.PushToken)).ToList();
                    if (targets.Count == 0)
                    {
                        await AddDeliveryAsync(channel, $"user:{userId}", $"user:{userId.ToString()[..8]}…", title, body);
                    }
                    foreach (var d in targets)
                    {
                        await AddDeliveryAsync(channel, d.PushToken!, $"{d.Platform} device {d.DeviceId[..Math.Min(6, d.DeviceId.Length)]}…", title, body);
                    }
                    break;
            }
        }

        async Task AddDeliveryAsync(NotificationChannel channel, string recipient, string masked, string? subject, string text)
        {
            var delivery = new NotificationDelivery(GuidGenerator.Create(), channel, recipient, masked, t.Code, text, Clock.Now)
            {
                NotificationId = n.Id,
                UserId = userId,
                Language = lang,
                Subject = subject,
                CaseId = caseId
            };
            await _deliveries.InsertAsync(delivery);
        }
    }
}

/// <summary>Notification template codes.</summary>
public static class NotificationTemplates
{
    public const string CoverageActivated = "CoverageActivated";
    public const string CoverageEnded = "CoverageEnded";
    public const string EmergencyReceived = "EmergencyReceived";
    public const string NewEmergencyForOperations = "NewEmergencyForOperations";
    public const string CaseAssigned = "CaseAssigned";
    public const string CaseAssignedToOfficer = "CaseAssignedToOfficer";
    public const string InsuranceReferral = "InsuranceReferral";
    public const string InsuranceResponse = "InsuranceResponse";
    public const string HospitalAccepted = "HospitalAccepted";
    public const string GopIssued = "GopIssued";
    public const string NewMessage = "NewMessage";
    public const string EvacuationUpdate = "EvacuationUpdate";
    public const string SlaBreach = "SlaBreach";
    public const string SlaWarning = "SlaWarning";
    public const string CaseResolved = "CaseResolved";
    public const string CaseStatusUpdate = "CaseStatusUpdate";
    public const string EmbassyCaseInJurisdiction = "EmbassyCaseInJurisdiction";
    public const string ExceptionalRequestSubmitted = "ExceptionalRequestSubmitted";
    public const string ExceptionalDecision = "ExceptionalDecision";
    public const string CrashDetected = "CrashDetected";
    public const string DocumentRequested = "DocumentRequested";
    public const string Escalation = "Escalation";
    public const string IntegrationFailure = "IntegrationFailure";
    public const string MedicalReviewRequested = "MedicalReviewRequested";
}
