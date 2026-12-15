using SMS.Domain.Common;

namespace SMS.Domain.Entities.Students;

public enum AdmissionStatus
{
    Submitted = 1,
    UnderReview = 2,
    Accepted = 3,
    Rejected = 4,
    Enrolled = 5,
    Withdrawn = 6
}

/// <summary>An applicant's request to join a program. No user account exists until the applicant is enrolled.</summary>
public class AdmissionApplication : BaseEntity
{
    public string ReferenceNumber { get; private set; } = string.Empty;
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string? PhoneNumber { get; private set; }
    public DateOnly DateOfBirth { get; private set; }
    public Guid ProgramId { get; private set; }
    public string PreviousSchool { get; private set; } = string.Empty;
    public decimal? PreviousGpa { get; private set; }
    public string? Statement { get; private set; }

    public AdmissionStatus Status { get; private set; } = AdmissionStatus.Submitted;
    public string? DecisionNote { get; private set; }
    public Guid? ReviewedByUserId { get; private set; }
    public DateTime? ReviewedAtUtc { get; private set; }
    public Guid? StudentId { get; private set; }

    private AdmissionApplication() { }

    public AdmissionApplication(string referenceNumber, string firstName, string lastName, string email, string? phone,
        DateOnly dateOfBirth, Guid programId, string previousSchool, decimal? previousGpa, string? statement)
    {
        ReferenceNumber = referenceNumber;
        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        Email = email.Trim().ToLowerInvariant();
        PhoneNumber = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
        DateOfBirth = dateOfBirth;
        ProgramId = programId;
        PreviousSchool = previousSchool.Trim();
        PreviousGpa = previousGpa;
        Statement = string.IsNullOrWhiteSpace(statement) ? null : statement.Trim();
    }

    public void Decide(AdmissionStatus status, Guid reviewerUserId, string? note)
    {
        Status = status;
        ReviewedByUserId = reviewerUserId;
        ReviewedAtUtc = DateTime.UtcNow;
        DecisionNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        MarkUpdated();
    }

    public void MarkEnrolled(Guid studentId)
    {
        Status = AdmissionStatus.Enrolled;
        StudentId = studentId;
        MarkUpdated();
    }

    public void Withdraw()
    {
        Status = AdmissionStatus.Withdrawn;
        MarkUpdated();
    }
}
