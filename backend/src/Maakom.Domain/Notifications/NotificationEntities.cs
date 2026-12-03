using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Entities.Auditing;

namespace Maakom.Notifications;

/// <summary>In-app notification for a platform user (persisted, pushed in real time over SignalR).</summary>
public class Notification : Entity<Guid>, IHasCreationTime
{
    public Guid UserId { get; set; }
    public string TemplateCode { get; set; } = default!;
    public string TitleEn { get; set; } = default!;
    public string TitleAr { get; set; } = default!;
    public string BodyEn { get; set; } = default!;
    public string BodyAr { get; set; } = default!;
    public Guid? CaseId { get; set; }
    public string? CaseReference { get; set; }
    public string? Link { get; set; }
    public string Severity { get; set; } = "info";
    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }
    public DateTime CreationTime { get; set; }

    protected Notification() { }

    public Notification(Guid id, Guid userId, string templateCode, DateTime at) : base(id)
    {
        UserId = userId;
        TemplateCode = templateCode;
        CreationTime = at;
    }
}

/// <summary>
/// An external message (SMS, WhatsApp, email, push) queued for delivery through a provider adapter.
/// In the default demonstration environment these are delivered to the simulated gateway only and shown in the delivery inbox.
/// </summary>
public class NotificationDelivery : Entity<Guid>, IHasCreationTime
{
    public Guid? NotificationId { get; set; }
    public Guid? UserId { get; set; }
    public NotificationChannel Channel { get; set; }
    /// <summary>Masked recipient for display (e.g. +966 5•• ••• 123).</summary>
    public string RecipientMasked { get; set; } = default!;
    /// <summary>Full recipient address, needed by the provider adapter. Never logged.</summary>
    public string Recipient { get; set; } = default!;
    public string Language { get; set; } = "ar";
    public string? Subject { get; set; }
    public string Body { get; set; } = default!;
    public string TemplateCode { get; set; } = default!;
    public Guid? CaseId { get; set; }
    public DeliveryStatus Status { get; set; }
    public string? Provider { get; set; }
    public string? ExternalMessageId { get; set; }
    public int Attempts { get; set; }
    public DateTime? NextAttemptAt { get; set; }
    public DateTime? SentAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public string? LastError { get; set; }
    public DateTime CreationTime { get; set; }

    protected NotificationDelivery() { }

    public NotificationDelivery(Guid id, NotificationChannel channel, string recipient, string recipientMasked, string templateCode, string body, DateTime at) : base(id)
    {
        Channel = channel;
        Recipient = recipient;
        RecipientMasked = recipientMasked;
        TemplateCode = templateCode;
        Body = body;
        CreationTime = at;
        Status = DeliveryStatus.Pending;
        NextAttemptAt = at;
    }
}

/// <summary>Configurable bilingual notification template. Placeholders use the <c>{{name}}</c> syntax.</summary>
public class NotificationTemplate : FullAuditedAggregateRoot<Guid>
{
    public string Code { get; set; } = default!;
    public string TitleEn { get; set; } = default!;
    public string TitleAr { get; set; } = default!;
    public string BodyEn { get; set; } = default!;
    public string BodyAr { get; set; } = default!;
    /// <summary>Comma-separated external channels used in addition to in-app (e.g. "Push,Sms").</summary>
    public string ExternalChannels { get; set; } = "";
    public string Severity { get; set; } = "info";
    public bool IsActive { get; set; } = true;

    protected NotificationTemplate() { }

    public NotificationTemplate(Guid id, string code, string titleEn, string titleAr, string bodyEn, string bodyAr, string externalChannels, string severity = "info") : base(id)
    {
        Code = code;
        TitleEn = titleEn;
        TitleAr = titleAr;
        BodyEn = bodyEn;
        BodyAr = bodyAr;
        ExternalChannels = externalChannels;
        Severity = severity;
    }
}
