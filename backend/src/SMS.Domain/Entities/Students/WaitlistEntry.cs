using SMS.Domain.Common;

namespace SMS.Domain.Entities.Students;

public enum WaitlistStatus
{
    Waiting = 1,
    Offered = 2,    // a seat is held for this student until OfferExpiresAtUtc
    Enrolled = 3,
    Cancelled = 4,
    Expired = 5
}

/// <summary>A student's place in the queue for a full section. Queue order is JoinedAtUtc.</summary>
public class WaitlistEntry : BaseEntity
{
    public Guid StudentId { get; private set; }
    public Guid CourseSectionId { get; private set; }
    public WaitlistStatus Status { get; private set; } = WaitlistStatus.Waiting;
    public DateTime JoinedAtUtc { get; private set; } = DateTime.UtcNow;
    public DateTime? OfferExpiresAtUtc { get; private set; }

    private WaitlistEntry() { }

    public WaitlistEntry(Guid studentId, Guid courseSectionId)
    {
        StudentId = studentId;
        CourseSectionId = courseSectionId;
    }

    public bool HasLiveOffer(DateTime nowUtc) => Status == WaitlistStatus.Offered && OfferExpiresAtUtc > nowUtc;

    public void Offer(DateTime expiresAtUtc)
    {
        Status = WaitlistStatus.Offered;
        OfferExpiresAtUtc = expiresAtUtc;
        MarkUpdated();
    }

    public void MarkEnrolled() { Status = WaitlistStatus.Enrolled; MarkUpdated(); }
    public void Cancel() { Status = WaitlistStatus.Cancelled; MarkUpdated(); }
    public void Expire() { Status = WaitlistStatus.Expired; MarkUpdated(); }
}
