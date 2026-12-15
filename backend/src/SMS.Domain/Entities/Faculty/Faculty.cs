using SMS.Domain.Common;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Security;
using SMS.Domain.Enums;

namespace SMS.Domain.Entities.Faculty;

public class FacultyProfile : BaseEntity
{
    public Guid UserId { get; private set; }
    public User User { get; private set; } = null!;

    public Guid DepartmentId { get; private set; }
    public Department Department { get; private set; } = null!;

    public string Title { get; private set; } = string.Empty; // e.g. "Associate Professor"
    public string OfficeLocation { get; private set; } = string.Empty;
    public int MaxTeachingLoadCredits { get; private set; } = 12;

    private FacultyProfile() { }

    public FacultyProfile(Guid userId, Guid departmentId, string title, string officeLocation, int maxTeachingLoadCredits = 12)
    {
        UserId = userId;
        DepartmentId = departmentId;
        Title = title.Trim();
        OfficeLocation = officeLocation.Trim();
        MaxTeachingLoadCredits = maxTeachingLoadCredits;
    }

    public void Update(string title, string officeLocation, int maxLoad)
    {
        Title = title.Trim();
        OfficeLocation = officeLocation.Trim();
        MaxTeachingLoadCredits = maxLoad;
        MarkUpdated();
    }
}

public class FacultyLeaveRequest : BaseEntity
{
    public Guid FacultyUserId { get; private set; }
    public User FacultyUser { get; private set; } = null!;

    public Guid DepartmentId { get; private set; }
    public Department Department { get; private set; } = null!;

    public LeaveType LeaveType { get; private set; }
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }
    public string Reason { get; private set; } = string.Empty;

    public Guid? SubstituteFacultyUserId { get; private set; }
    public User? SubstituteFacultyUser { get; private set; }

    public ApprovalStatus Status { get; private set; } = ApprovalStatus.Pending;

    public Guid? ChairReviewedByUserId { get; private set; }
    public User? ChairReviewedByUser { get; private set; }
    public DateTime? ChairReviewedAtUtc { get; private set; }
    public string? ChairDecisionNotes { get; private set; }

    public Guid? DeanReviewedByUserId { get; private set; }
    public User? DeanReviewedByUser { get; private set; }
    public DateTime? DeanReviewedAtUtc { get; private set; }
    public string? DeanDecisionNotes { get; private set; }

    private FacultyLeaveRequest() { }

    public FacultyLeaveRequest(
        Guid facultyUserId,
        Guid departmentId,
        LeaveType leaveType,
        DateOnly startDate,
        DateOnly endDate,
        string reason,
        Guid? substituteFacultyUserId = null)
    {
        if (endDate < startDate)
            throw new ArgumentException("Leave EndDate cannot precede StartDate.");

        FacultyUserId = facultyUserId;
        DepartmentId = departmentId;
        LeaveType = leaveType;
        StartDate = startDate;
        EndDate = endDate;
        Reason = reason.Trim();
        SubstituteFacultyUserId = substituteFacultyUserId;
        Status = ApprovalStatus.Pending;
    }

    public void ChairApprove(Guid chairUserId, string? notes)
    {
        ChairReviewedByUserId = chairUserId;
        ChairReviewedAtUtc = DateTime.UtcNow;
        ChairDecisionNotes = notes?.Trim();
        // Advances to Dean review
        MarkUpdated();
    }

    public void ChairReject(Guid chairUserId, string notes)
    {
        ChairReviewedByUserId = chairUserId;
        ChairReviewedAtUtc = DateTime.UtcNow;
        ChairDecisionNotes = notes.Trim();
        Status = ApprovalStatus.Rejected;
        MarkUpdated();
    }

    public void DeanApprove(Guid deanUserId, string? notes)
    {
        DeanReviewedByUserId = deanUserId;
        DeanReviewedAtUtc = DateTime.UtcNow;
        DeanDecisionNotes = notes?.Trim();
        Status = ApprovalStatus.Approved;
        MarkUpdated();
    }

    public void DeanReject(Guid deanUserId, string notes)
    {
        DeanReviewedByUserId = deanUserId;
        DeanReviewedAtUtc = DateTime.UtcNow;
        DeanDecisionNotes = notes.Trim();
        Status = ApprovalStatus.Rejected;
        MarkUpdated();
    }
}
