using SMS.Domain.Common;

namespace SMS.Domain.Entities.Students;

public enum TransferCreditStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3
}

/// <summary>Credit earned elsewhere. Counts toward credits and (when mapped to a course) requirements, never toward GPA.</summary>
public class TransferCredit : BaseEntity
{
    public Guid StudentId { get; private set; }
    public string Institution { get; private set; } = string.Empty;
    public string ExternalCourseCode { get; private set; } = string.Empty;
    public string ExternalCourseTitle { get; private set; } = string.Empty;
    public int ExternalCredits { get; private set; }
    public string? ExternalGrade { get; private set; }

    public TransferCreditStatus Status { get; private set; } = TransferCreditStatus.Pending;
    public Guid? MappedCourseId { get; private set; }
    public int CreditsAwarded { get; private set; }
    public string? StudentNote { get; private set; }
    public string? DecisionNote { get; private set; }
    public Guid? ReviewedByUserId { get; private set; }
    public DateTime? ReviewedAtUtc { get; private set; }

    private TransferCredit() { }

    public TransferCredit(Guid studentId, string institution, string externalCode, string externalTitle,
        int externalCredits, string? externalGrade, string? studentNote)
    {
        StudentId = studentId;
        Institution = institution.Trim();
        ExternalCourseCode = externalCode.Trim();
        ExternalCourseTitle = externalTitle.Trim();
        ExternalCredits = externalCredits;
        ExternalGrade = string.IsNullOrWhiteSpace(externalGrade) ? null : externalGrade.Trim();
        StudentNote = string.IsNullOrWhiteSpace(studentNote) ? null : studentNote.Trim();
    }

    public void Approve(Guid reviewerUserId, Guid? mappedCourseId, int creditsAwarded, string? note)
    {
        Status = TransferCreditStatus.Approved;
        MappedCourseId = mappedCourseId;
        CreditsAwarded = creditsAwarded;
        Decide(reviewerUserId, note);
    }

    public void Reject(Guid reviewerUserId, string note)
    {
        Status = TransferCreditStatus.Rejected;
        MappedCourseId = null;
        CreditsAwarded = 0;
        Decide(reviewerUserId, note);
    }

    private void Decide(Guid reviewerUserId, string? note)
    {
        ReviewedByUserId = reviewerUserId;
        ReviewedAtUtc = DateTime.UtcNow;
        DecisionNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        MarkUpdated();
    }
}
