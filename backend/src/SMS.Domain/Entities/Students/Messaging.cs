using SMS.Domain.Common;

namespace SMS.Domain.Entities.Students;

/// <summary>A one-to-one conversation. Who may start one is decided by the application, not stored here.</summary>
public class MessageThread : BaseEntity
{
    public string Subject { get; private set; } = string.Empty;
    public Guid StarterUserId { get; private set; }
    public Guid OtherUserId { get; private set; }
    public DateTime LastMessageAtUtc { get; private set; } = DateTime.UtcNow;
    public DateTime? StarterLastReadAtUtc { get; private set; }
    public DateTime? OtherLastReadAtUtc { get; private set; }

    private MessageThread() { }

    public MessageThread(string subject, Guid starterUserId, Guid otherUserId)
    {
        Subject = subject.Trim();
        StarterUserId = starterUserId;
        OtherUserId = otherUserId;
        StarterLastReadAtUtc = DateTime.UtcNow;
    }

    public bool HasParticipant(Guid userId) => userId == StarterUserId || userId == OtherUserId;
    public Guid PeerOf(Guid userId) => userId == StarterUserId ? OtherUserId : StarterUserId;

    public void Touch(Guid senderUserId)
    {
        LastMessageAtUtc = DateTime.UtcNow;
        MarkRead(senderUserId);
    }

    public DateTime? LastReadBy(Guid userId) => userId == StarterUserId ? StarterLastReadAtUtc : OtherLastReadAtUtc;

    public void MarkRead(Guid userId)
    {
        if (userId == StarterUserId) StarterLastReadAtUtc = DateTime.UtcNow;
        else if (userId == OtherUserId) OtherLastReadAtUtc = DateTime.UtcNow;
        MarkUpdated();
    }
}

public class Message : BaseEntity
{
    public Guid ThreadId { get; private set; }
    public Guid SenderUserId { get; private set; }
    public string Body { get; private set; } = string.Empty;

    private Message() { }

    public Message(Guid threadId, Guid senderUserId, string body)
    {
        ThreadId = threadId;
        SenderUserId = senderUserId;
        Body = body.Trim();
    }
}
