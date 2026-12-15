using SMS.Domain.Common;

namespace SMS.Domain.Entities.Security;

/// <summary>An in-app message for one user (payment decisions, grade-change outcomes, holds...).</summary>
public class Notification : BaseEntity
{
    public Guid UserId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Message { get; private set; } = string.Empty;
    public DateTime? ReadAtUtc { get; private set; }

    private Notification() { }

    public Notification(Guid userId, string title, string message)
    {
        UserId = userId;
        Title = title.Trim();
        Message = message.Trim();
    }

    public void MarkRead(DateTime utcNow) => ReadAtUtc ??= utcNow;
}
