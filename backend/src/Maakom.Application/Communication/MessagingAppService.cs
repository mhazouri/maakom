using Volo.Abp.Settings;
using Maakom.Cases;
using Maakom.Documents;
using Maakom.Events;
using Maakom.Notifications;
using Maakom.Permissions;
using Maakom.Security;
using Maakom.Settings;
using Maakom.Sla;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Content;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.EventBus.Local;

namespace Maakom.Communication;

public class SendMediaMessageInput
{
    public IRemoteStreamContent File { get; set; } = default!;
    public ConversationType ConversationType { get; set; } = ConversationType.CitizenOperations;
    public MessageType Type { get; set; } = MessageType.Image;
    public string? Body { get; set; }
    public string? ClientMessageId { get; set; }
}

/// <summary>
/// Persistent, real-time case conversations: citizen ↔ operations, operations ↔ insurer/assistance, operations ↔ embassy.
/// Participation in each conversation type is enforced on the backend.
/// </summary>
[Authorize]
public class MessagingAppService : MaakomAppService
{
    private readonly IRepository<Conversation, Guid> _conversations;
    private readonly IRepository<Message, Guid> _messages;
    private readonly IRepository<Attachment, Guid> _attachments;
    private readonly DocumentAppService _documents;
    private readonly NotificationManager _notifications;
    private readonly SlaManager _sla;
    private readonly ILocalEventBus _events;

    public MessagingAppService(IRepository<Conversation, Guid> conversations, IRepository<Message, Guid> messages, IRepository<Attachment, Guid> attachments,
        DocumentAppService documents, NotificationManager notifications, SlaManager sla, ILocalEventBus events)
    {
        _conversations = conversations;
        _messages = messages;
        _attachments = attachments;
        _documents = documents;
        _notifications = notifications;
        _sla = sla;
        _events = events;
    }

    /// <summary>Which conversations the caller may participate in for this case.</summary>
    private List<ConversationType> AllowedTypes(EmergencyCase c, ActorScope actor)
    {
        var types = new List<ConversationType>();
        if (actor.IsCitizen)
        {
            types.Add(ConversationType.CitizenOperations); // owner and authorised family followers (followers read-only)
        }
        else if (actor.SeesAllCases)
        {
            types.AddRange([ConversationType.CitizenOperations, ConversationType.OperationsPartner, ConversationType.OperationsEmbassy]);
        }
        else if (actor.IsInsurer || actor.IsAssistanceProvider)
        {
            types.Add(ConversationType.OperationsPartner);
        }
        else if (actor.IsEmbassy)
        {
            types.Add(ConversationType.OperationsEmbassy);
        }
        return types;
    }

    private bool CanWrite(EmergencyCase c, ActorScope actor, ConversationType type)
    {
        if (!AllowedTypes(c, actor).Contains(type)) return false;
        if (actor.IsCitizen) return AccessPolicy.IsCaseOwner(c, actor);
        if (actor.HasRole(MaakomRoles.Auditor) || actor.HasRole(MaakomRoles.GovernanceReviewer) || actor.HasRole(MaakomRoles.SystemAdministrator)) return false;
        return true;
    }

    private async Task<Conversation> GetOrCreateAsync(Guid id, ConversationType type)
    {
        var conv = await _conversations.FirstOrDefaultAsync(x => x.CaseId == id && x.Type == type);
        if (conv is not null) return conv;
        conv = new Conversation(GuidGenerator.Create(), id, type);
        await _conversations.InsertAsync(conv, autoSave: true);
        return conv;
    }

    [Authorize(MaakomPermissions.Cases.Default)]
    public async Task<List<ConversationDto>> GetConversationsAsync(Guid id)
    {
        var (c, actor) = await GetVisibleCaseAsync(id);
        var result = new List<ConversationDto>();
        foreach (var type in AllowedTypes(c, actor))
        {
            var conv = await _conversations.FirstOrDefaultAsync(x => x.CaseId == c.Id && x.Type == type);
            var unread = conv is null ? 0 : await _messages.CountAsync(m => m.ConversationId == conv.Id && m.ReadAt == null && m.SenderUserId != actor.UserId);
            result.Add(new ConversationDto { Id = conv?.Id ?? Guid.Empty, CaseId = c.Id, Type = type, LastMessageAt = conv?.LastMessageAt, UnreadCount = unread });
        }
        return result;
    }

    [Authorize(MaakomPermissions.Cases.Default)]
    public async Task<List<MessageDto>> GetMessagesAsync(Guid id, ConversationType conversationType = ConversationType.CitizenOperations, DateTime? after = null)
    {
        var (c, actor) = await GetVisibleCaseAsync(id);
        if (!AllowedTypes(c, actor).Contains(conversationType)) Forbid("You are not a participant in this conversation.");
        var conv = await _conversations.FirstOrDefaultAsync(x => x.CaseId == c.Id && x.Type == conversationType);
        if (conv is null) return new();
        var q = await _messages.GetQueryableAsync();
        q = q.Where(m => m.ConversationId == conv.Id);
        if (after.HasValue) q = q.Where(m => m.SentAt > after.Value.ToUniversalTime());
        var list = await AsyncExecuter.ToListAsync(q.OrderBy(m => m.SentAt).Take(500));
        var attachmentIds = list.Where(m => m.AttachmentId.HasValue).Select(m => m.AttachmentId!.Value).ToList();
        var attachments = attachmentIds.Count == 0 ? new Dictionary<Guid, Attachment>() : (await _attachments.GetListAsync(a => attachmentIds.Contains(a.Id))).ToDictionary(a => a.Id);
        return list.Select(m => Map(m, actor, m.AttachmentId.HasValue ? attachments.GetValueOrDefault(m.AttachmentId.Value) : null)).ToList();
    }

    [Authorize(MaakomPermissions.Messaging.Send)]
    public async Task<MessageDto> SendAsync(Guid id, SendMessageInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Messaging.Send);
        Require(!string.IsNullOrWhiteSpace(input.Body) || input.AttachmentId.HasValue, "A message needs text or an attachment.");
        Attachment? attachment = null;
        if (input.AttachmentId.HasValue)
        {
            attachment = await _attachments.GetAsync(input.AttachmentId.Value);
            Require(attachment.CaseId == c.Id, "The attachment belongs to another case.");
        }
        var type = attachment is null ? MessageType.Text
            : attachment.Category == AttachmentCategory.VoiceRecording ? MessageType.Voice
            : attachment.Category == AttachmentCategory.Photo ? MessageType.Image : MessageType.Document;
        return await PostAsync(c, actor, input.ConversationType, type, input.Body, attachment, input.ClientMessageId);
    }

    /// <summary>Sends a voice note, photo or document in one call (upload + message).</summary>
    [Authorize(MaakomPermissions.Messaging.Send)]
    public async Task<MessageDto> SendMediaAsync(Guid id, SendMediaMessageInput input)
    {
        var (c, actor) = await GetCaseForActionAsync(id, MaakomPermissions.Messaging.Send);
        if (!CanWrite(c, actor, input.ConversationType)) Forbid("You cannot write in this conversation.");
        if (!string.IsNullOrWhiteSpace(input.ClientMessageId))
        {
            var existing = await _messages.FirstOrDefaultAsync(m => m.SenderUserId == actor.UserId && m.ClientMessageId == input.ClientMessageId);
            if (existing is not null) return Map(existing, actor, existing.AttachmentId.HasValue ? await _attachments.FindAsync(existing.AttachmentId.Value) : null);
        }
        var category = input.Type switch
        {
            MessageType.Voice => AttachmentCategory.VoiceRecording,
            MessageType.Image => AttachmentCategory.Photo,
            _ => AttachmentCategory.MedicalReport
        };
        var visibility = input.ConversationType == ConversationType.CitizenOperations ? CaseVisibility.Citizen : CaseVisibility.Partner;
        var maxMb = await SettingProvider.GetAsync(MaakomSettingNames.AttachmentMaxSizeMb, 10);
        var attachment = await _documents.StoreAsync(input.File, category, visibility, input.Body, c, actor.OrganizationId, actor.Name, maxMb);
        return await PostAsync(c, actor, input.ConversationType, input.Type, input.Body, attachment, input.ClientMessageId);
    }

    private async Task<MessageDto> PostAsync(EmergencyCase c, ActorScope actor, ConversationType convType, MessageType type, string? body, Attachment? attachment, string? clientMessageId)
    {
        if (!CanWrite(c, actor, convType)) Forbid("You cannot write in this conversation.");
        if (!c.IsActive && !actor.SeesAllCases) Forbid("The case is no longer active.");

        if (!string.IsNullOrWhiteSpace(clientMessageId))
        {
            var existing = await _messages.FirstOrDefaultAsync(m => m.SenderUserId == actor.UserId && m.ClientMessageId == clientMessageId);
            if (existing is not null) return Map(existing, actor, attachment);
        }

        var conv = await GetOrCreateAsync(c.Id, convType);
        var kind = actor.IsCitizen ? ParticipantKind.Citizen
            : actor.SeesAllCases ? ParticipantKind.Operations
            : actor.IsEmbassy ? ParticipantKind.Embassy : ParticipantKind.Partner;
        var msg = new Message(GuidGenerator.Create(), conv.Id, c.Id, actor.Name, kind, type, Clock.Now)
        {
            SenderUserId = actor.UserId,
            SenderOrganizationId = actor.OrganizationId,
            Body = body?.Trim(),
            AttachmentId = attachment?.Id,
            ClientMessageId = clientMessageId
        };
        await _messages.InsertAsync(msg, autoSave: true);
        conv.LastMessageAt = msg.SentAt;
        await _conversations.UpdateAsync(conv);

        // An operations message to the citizen counts as citizen contact / case update for SLA purposes.
        if (kind == ParticipantKind.Operations && convType == ConversationType.CitizenOperations && c.IsActive)
        {
            c.RecordCitizenContact(Clock.Now);
            await _sla.MeetAsync(c, SlaAction.InitialCitizenContact, Clock.Now);
            await _sla.MeetAsync(c, SlaAction.CriticalCaseUpdate, Clock.Now);
            await _sla.MeetAsync(c, SlaAction.RegularCaseUpdate, Clock.Now);
            if (c.Status == EmergencyCaseStatus.Assigned) await Workflow.EnsureInProgressAsync(c, actor);
            await CaseRepository.UpdateAsync(c);
        }

        // Notify the other side.
        var data = new Dictionary<string, string?> { ["caseReference"] = c.ReferenceNumber, ["sender"] = actor.Name };
        if (convType == ConversationType.CitizenOperations)
        {
            if (kind == ParticipantKind.Operations && c.CitizenId.HasValue)
                await _notifications.NotifyCitizenAsync(NotificationTemplates.NewMessage, c.CitizenId.Value, data, c.Id, c.ReferenceNumber);
            else if (kind == ParticipantKind.Citizen && c.AssignedOfficerId.HasValue)
                await _notifications.NotifyUsersAsync(NotificationTemplates.NewMessage, [c.AssignedOfficerId.Value], data, c.Id, c.ReferenceNumber);
        }
        else if (kind != ParticipantKind.Operations && c.AssignedOfficerId.HasValue)
        {
            await _notifications.NotifyUsersAsync(NotificationTemplates.NewMessage, [c.AssignedOfficerId.Value], data, c.Id, c.ReferenceNumber);
        }

        await _events.PublishAsync(new CaseMessagePostedEvent
        {
            CaseId = c.Id,
            ConversationId = conv.Id,
            ConversationType = convType,
            MessageId = msg.Id,
            CitizenId = c.CitizenId,
            InsuranceCompanyId = c.InsuranceCompanyId,
            AssistanceOrganizationId = c.AssistanceProviderId,
            EmbassyOrganizationId = c.EmbassyOrganizationId,
            CountryCode = c.CountryCode,
            SenderName = actor.Name
        }, onUnitOfWorkComplete: true);
        await Audit.LogAsync(actor, "Message.Sent", nameof(Message), msg.Id, c.Id, $"conversation={convType}; type={type}");
        return Map(msg, actor, attachment);
    }

    /// <summary>Marks the other party's messages as delivered or read (recipient-side receipts).</summary>
    [Authorize(MaakomPermissions.Cases.Default)]
    public async Task<int> MarkAsync(Guid id, MarkMessagesInput input)
    {
        var (c, actor) = await GetVisibleCaseAsync(id);
        if (!AllowedTypes(c, actor).Contains(input.ConversationType)) Forbid();
        var conv = await _conversations.FirstOrDefaultAsync(x => x.CaseId == c.Id && x.Type == input.ConversationType);
        if (conv is null) return 0;
        var read = input.Status.Equals("Read", StringComparison.OrdinalIgnoreCase);
        var pending = await _messages.GetListAsync(m => m.ConversationId == conv.Id && m.SenderUserId != actor.UserId && (read ? m.ReadAt == null : m.DeliveredAt == null));
        // Staff reading a citizen conversation must not mark messages from colleagues as "read by the citizen".
        if (!actor.IsCitizen && input.ConversationType == ConversationType.CitizenOperations)
            pending = pending.Where(m => m.SenderKind == ParticipantKind.Citizen).ToList();
        if (actor.IsCitizen) pending = pending.Where(m => m.SenderKind != ParticipantKind.Citizen).ToList();
        foreach (var m in pending)
        {
            m.DeliveredAt ??= Clock.Now;
            if (read) m.ReadAt ??= Clock.Now;
        }
        await _messages.UpdateManyAsync(pending);
        if (pending.Count > 0)
        {
            await _events.PublishAsync(new MessageStatusChangedEvent
            {
                CaseId = c.Id, ConversationId = conv.Id, MessageIds = pending.Select(m => m.Id).ToList(), Status = read ? "Read" : "Delivered"
            }, onUnitOfWorkComplete: true);
        }
        return pending.Count;
    }

    private static MessageDto Map(Message m, ActorScope actor, Attachment? attachment) => new()
    {
        Id = m.Id,
        ConversationId = m.ConversationId,
        CaseId = m.CaseId,
        SenderUserId = m.SenderUserId,
        SenderName = m.SenderName,
        SenderKind = m.SenderKind,
        Type = m.Type,
        Body = m.Body,
        Attachment = attachment is null ? null : CaseViewBuilder.MapAttachment(attachment),
        ClientMessageId = m.ClientMessageId,
        SentAt = m.SentAt,
        DeliveredAt = m.DeliveredAt,
        ReadAt = m.ReadAt,
        Status = m.Status,
        IsMine = m.SenderUserId.HasValue && m.SenderUserId == actor.UserId
    };
}
