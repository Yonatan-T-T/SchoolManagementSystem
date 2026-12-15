using SMS.Domain.Common;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Students;
using SMS.Domain.Entities.Security;
using SMS.Domain.Enums;

namespace SMS.Domain.Entities.Coursework;

public class Assignment : BaseEntity
{
    public Guid CourseSectionId { get; private set; }
    public CourseSection CourseSection { get; private set; } = null!;

    public string Title { get; private set; } = string.Empty;
    public string InstructionsHtml { get; private set; } = string.Empty;
    public decimal MaxScore { get; private set; } = 100m;
    public decimal WeightPercentage { get; private set; } = 10m; // e.g. 10% of total grade
    public DateTime DueDateUtc { get; private set; }
    public bool AllowLateSubmission { get; private set; } = false;

    public ICollection<AssignmentSubmission> Submissions { get; private set; } = new List<AssignmentSubmission>();

    private Assignment() { }

    public Assignment(
        Guid courseSectionId,
        string title,
        string instructionsHtml,
        decimal maxScore,
        decimal weightPercentage,
        DateTime dueDateUtc,
        bool allowLateSubmission = false)
    {
        CourseSectionId = courseSectionId;
        Title = title.Trim();
        InstructionsHtml = instructionsHtml.Trim();
        MaxScore = maxScore;
        WeightPercentage = weightPercentage;
        DueDateUtc = dueDateUtc;
        AllowLateSubmission = allowLateSubmission;
    }

    public bool IsSubmissionAllowed(DateTime currentUtc) =>
        currentUtc <= DueDateUtc || AllowLateSubmission;

    public void Update(
        string title,
        string instructionsHtml,
        decimal maxScore,
        decimal weightPercentage,
        DateTime dueDateUtc,
        bool allowLateSubmission)
    {
        Title = title.Trim();
        InstructionsHtml = instructionsHtml.Trim();
        MaxScore = maxScore;
        WeightPercentage = weightPercentage;
        DueDateUtc = dueDateUtc;
        AllowLateSubmission = allowLateSubmission;
        MarkUpdated();
    }
}

public class AssignmentSubmission : BaseEntity
{
    public Guid AssignmentId { get; private set; }
    public Assignment Assignment { get; private set; } = null!;

    public Guid StudentId { get; private set; }
    public Student Student { get; private set; } = null!;

    public DateTime SubmittedAtUtc { get; private set; } = DateTime.UtcNow;
    public string FileAttachmentUrl { get; private set; } = string.Empty;
    public string StoredFileName { get; private set; } = string.Empty;
    public string OriginalFileName { get; private set; } = string.Empty;
    public string? StudentComments { get; private set; }

    public decimal? Score { get; private set; }
    public string? FeedbackHtml { get; private set; }
    public Guid? GradedByUserId { get; private set; }
    public User? GradedByUser { get; private set; }
    public DateTime? GradedAtUtc { get; private set; }
    public AssignmentSubmissionStatus Status { get; private set; } = AssignmentSubmissionStatus.Submitted;

    private AssignmentSubmission() { }

    public AssignmentSubmission(
        Guid assignmentId,
        Guid studentId,
        string fileAttachmentUrl,
        string storedFileName,
        string originalFileName,
        string? studentComments,
        bool isLate)
    {
        AssignmentId = assignmentId;
        StudentId = studentId;
        FileAttachmentUrl = fileAttachmentUrl.Trim();
        StoredFileName = storedFileName.Trim();
        OriginalFileName = originalFileName.Trim();
        StudentComments = studentComments?.Trim();
        SubmittedAtUtc = DateTime.UtcNow;
        Status = isLate ? AssignmentSubmissionStatus.Late : AssignmentSubmissionStatus.Submitted;
    }

    public void Grade(decimal score, string? feedbackHtml, Guid gradedByUserId)
    {
        if (score < 0 || score > Assignment.MaxScore)
            throw new ArgumentOutOfRangeException(nameof(score), $"Score must be between 0 and {Assignment.MaxScore}.");

        Score = Math.Round(score, 2);
        FeedbackHtml = feedbackHtml?.Trim();
        GradedByUserId = gradedByUserId;
        GradedAtUtc = DateTime.UtcNow;
        Status = AssignmentSubmissionStatus.Graded;
        MarkUpdated();
    }
}
