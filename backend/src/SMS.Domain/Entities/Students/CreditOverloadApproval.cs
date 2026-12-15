using SMS.Domain.Common;

namespace SMS.Domain.Entities.Students;

/// <summary>A dean-approved exception to the normal credit cap for one student in one semester.</summary>
public class CreditOverloadApproval : BaseEntity
{
    public Guid StudentId { get; private set; }
    public Student Student { get; private set; } = null!;

    public Guid SemesterId { get; private set; }
    public int ApprovedMaxCredits { get; private set; }
    public Guid ApprovedByUserId { get; private set; }
    public string? Justification { get; private set; }

    private CreditOverloadApproval() { }

    public CreditOverloadApproval(Guid studentId, Guid semesterId, int approvedMaxCredits, Guid approvedByUserId, string? justification)
    {
        StudentId = studentId;
        SemesterId = semesterId;
        Update(approvedMaxCredits, approvedByUserId, justification);
    }

    public void Update(int approvedMaxCredits, Guid approvedByUserId, string? justification)
    {
        if (approvedMaxCredits is < 1 or > 30)
            throw new ArgumentOutOfRangeException(nameof(approvedMaxCredits), "Approved credit limit must be between 1 and 30.");

        ApprovedMaxCredits = approvedMaxCredits;
        ApprovedByUserId = approvedByUserId;
        Justification = justification?.Trim();
        MarkUpdated();
    }
}
