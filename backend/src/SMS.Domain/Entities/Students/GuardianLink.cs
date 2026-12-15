using SMS.Domain.Common;

namespace SMS.Domain.Entities.Students;

/// <summary>
/// Read-only access for a parent or guardian to one student's record. Created by the student (their consent) or by the
/// registrar, and revocable by either at any time.
/// </summary>
public class GuardianLink : BaseEntity
{
    public Guid GuardianUserId { get; private set; }
    public Guid StudentId { get; private set; }
    public string Relationship { get; private set; } = string.Empty;
    public Guid CreatedByUserId { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTime? RevokedAtUtc { get; private set; }

    private GuardianLink() { }

    public GuardianLink(Guid guardianUserId, Guid studentId, string relationship, Guid createdByUserId)
    {
        GuardianUserId = guardianUserId;
        StudentId = studentId;
        Relationship = relationship.Trim();
        CreatedByUserId = createdByUserId;
    }

    public void Revoke()
    {
        IsActive = false;
        RevokedAtUtc = DateTime.UtcNow;
        MarkUpdated();
    }
}
