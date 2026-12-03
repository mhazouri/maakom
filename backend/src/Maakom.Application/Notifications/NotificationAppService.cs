using Volo.Abp.Users;
using Maakom.Citizens;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;

namespace Maakom.Notifications;

/// <summary>The caller's own in-app notification inbox.</summary>
[Authorize]
public class NotificationAppService : MaakomAppService
{
    private readonly IRepository<Notification, Guid> _notifications;

    public NotificationAppService(IRepository<Notification, Guid> notifications) => _notifications = notifications;

    public async Task<NotificationListDto> GetListAsync(int skipCount = 0, int maxResultCount = 30, bool unreadOnly = false)
    {
        var userId = CurrentUser.GetId();
        var q = (await _notifications.GetQueryableAsync()).Where(n => n.UserId == userId);
        if (unreadOnly) q = q.Where(n => !n.IsRead);
        var total = await AsyncExecuter.CountAsync(q);
        var unread = await AsyncExecuter.CountAsync((await _notifications.GetQueryableAsync()).Where(n => n.UserId == userId && !n.IsRead));
        var items = await AsyncExecuter.ToListAsync(q.OrderByDescending(n => n.CreationTime).Skip(skipCount).Take(Math.Min(maxResultCount, 100)));
        return new NotificationListDto
        {
            TotalCount = total,
            UnreadCount = unread,
            Items = items.Select(n => new NotificationDto
            {
                Id = n.Id, TemplateCode = n.TemplateCode, TitleEn = n.TitleEn, TitleAr = n.TitleAr, BodyEn = n.BodyEn, BodyAr = n.BodyAr,
                CaseId = n.CaseId, CaseReference = n.CaseReference, Link = n.Link, Severity = n.Severity, IsRead = n.IsRead, CreationTime = n.CreationTime
            }).ToList()
        };
    }

    public async Task MarkReadAsync(Guid id)
    {
        var userId = CurrentUser.GetId();
        var n = await _notifications.FirstOrDefaultAsync(x => x.Id == id && x.UserId == userId) ?? throw new EntityNotFoundException(typeof(Notification), id);
        n.IsRead = true;
        n.ReadAt = Clock.Now;
        await _notifications.UpdateAsync(n);
    }

    public async Task<int> MarkAllReadAsync()
    {
        var userId = CurrentUser.GetId();
        var list = await _notifications.GetListAsync(n => n.UserId == userId && !n.IsRead);
        foreach (var n in list)
        {
            n.IsRead = true;
            n.ReadAt = Clock.Now;
        }
        await _notifications.UpdateManyAsync(list);
        return list.Count;
    }
}
