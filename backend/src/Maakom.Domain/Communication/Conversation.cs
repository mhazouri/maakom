using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Entities.Auditing;

namespace Maakom.Communication;

public class Conversation : CreationAuditedAggregateRoot<Guid>
{
    public Guid CaseId { get; set; }
    public ConversationType Type { get; set; }
    public DateTime? LastMessageAt { get; set; }

    protected Conversation() { }

    public Conversation(Guid id, Guid caseId, ConversationType type) : base(id)
    {
        CaseId = caseId;
        Type = type;
    }
}

/// <summary>A persisted message. Delivery and read status are tracked from the recipient side.</summary>
public class Message : Entity<Guid>
{
    public Guid ConversationId { get; set; }
    public Guid CaseId { get; set; }
    public Guid? SenderUserId { get; set; }
    public string SenderName { get; set; } = default!;
    public ParticipantKind SenderKind { get; set; }
    public Guid? SenderOrganizationId { get; set; }
    public MessageType Type { get; set; }
    public string? Body { get; set; }
    public Guid? AttachmentId { get; set; }
    /// <summary>Client-generated id for idempotent sending from mobile clients with unreliable connectivity.</summary>
    public string? ClientMessageId { get; set; }
    public DateTime SentAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public DateTime? ReadAt { get; set; }

    protected Message() { }

    public Message(Guid id, Guid conversationId, Guid caseId, string senderName, ParticipantKind kind, MessageType type, DateTime sentAt) : base(id)
    {
        ConversationId = conversationId;
        CaseId = caseId;
        SenderName = senderName;
        SenderKind = kind;
        Type = type;
        SentAt = sentAt;
    }

    public MessageDeliveryStatus Status =>
        ReadAt.HasValue ? MessageDeliveryStatus.Read : DeliveredAt.HasValue ? MessageDeliveryStatus.Delivered : MessageDeliveryStatus.Sent;
}
