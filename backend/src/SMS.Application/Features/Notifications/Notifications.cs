using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Interfaces;
using SMS.Domain.Entities.Security;

namespace SMS.Application.Features.Notifications;

/// <summary>
/// Queues a notification on the current unit of work: the caller's own SaveChanges persists it, so the message
/// exists if and only if the action it reports was committed.
/// </summary>
public interface INotifier
{
    void Notify(Guid userId, string title, string message);
}

public class Notifier : INotifier
{
    private readonly ISMSDbContext _db;
    public Notifier(ISMSDbContext db) => _db = db;
    public void Notify(Guid userId, string title, string message) => _db.Notifications.Add(new Notification(userId, title, message));
}

public record NotificationDto(Guid Id, string Title, string Message, DateTime CreatedAtUtc, bool IsRead);
public record NotificationListDto(int UnreadCount, List<NotificationDto> Items);

public record GetMyNotificationsQuery : IRequest<NotificationListDto>;
public record MarkNotificationReadCommand(Guid? NotificationId) : IRequest<int>; // null = all

public class NotificationHandlers :
    IRequestHandler<GetMyNotificationsQuery, NotificationListDto>,
    IRequestHandler<MarkNotificationReadCommand, int>
{
    private readonly ISMSDbContext _db;
    private readonly ICurrentUserService _current;

    public NotificationHandlers(ISMSDbContext db, ICurrentUserService current)
    {
        _db = db;
        _current = current;
    }

    private Guid Me => _current.UserId ?? throw new ForbiddenAccessException("Sign in to see notifications.");

    public async Task<NotificationListDto> Handle(GetMyNotificationsQuery request, CancellationToken ct)
    {
        var me = Me;
        int unread = await _db.Notifications.CountAsync(n => n.UserId == me && n.ReadAtUtc == null, ct);
        var items = await _db.Notifications.AsNoTracking()
            .Where(n => n.UserId == me)
            .OrderByDescending(n => n.CreatedAtUtc)
            .Take(50)
            .Select(n => new NotificationDto(n.Id, n.Title, n.Message, n.CreatedAtUtc, n.ReadAtUtc != null))
            .ToListAsync(ct);
        return new NotificationListDto(unread, items);
    }

    public async Task<int> Handle(MarkNotificationReadCommand request, CancellationToken ct)
    {
        var me = Me;
        var query = _db.Notifications.Where(n => n.UserId == me && n.ReadAtUtc == null);
        if (request.NotificationId.HasValue) query = query.Where(n => n.Id == request.NotificationId.Value);
        var rows = await query.ToListAsync(ct);
        var now = DateTime.UtcNow;
        foreach (var n in rows) n.MarkRead(now);
        await _db.SaveChangesAsync(ct);
        return rows.Count;
    }
}
