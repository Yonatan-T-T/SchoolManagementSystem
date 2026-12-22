using SMS.Domain.Common;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Security;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;

namespace SMS.Domain.Entities.Coursework;

public class GradeRecord : BaseEntity, IConcurrencyAware
{
    public Guid EnrollmentId { get; private set; }
    public Enrollment Enrollment { get; private set; } = null!;

    public Guid StudentId { get; private set; }
    public Student Student { get; private set; } = null!;

    public Guid CourseSectionId { get; private set; }
    public CourseSection CourseSection { get; private set; } = null!;

    public decimal ContinuousAssessmentScore { get; private set; } = 0m;
    public decimal ExamScore { get; private set; } = 0m;
    public decimal FinalScore { get; private set; } = 0m;
    public string FinalLetterGrade { get; private set; } = "F";
    public decimal GradePoints { get; private set; } = 0.00m;
    /// <summary>K-12 kindergarten: a description per learning area instead of a mark.</summary>
    public DescriptiveResult? Descriptor { get; private set; }

    public bool IsLocked { get; private set; } = false;
    public DateTime? SubmittedToRegistrarAtUtc { get; private set; }
    public DateTime? ApprovedByRegistrarAtUtc { get; private set; }
    public byte[] RowVersion { get; set; } = [];

    public ICollection<GradeChangeRequest> GradeChangeRequests { get; private set; } = new List<GradeChangeRequest>();

    private GradeRecord() { }

    public GradeRecord(Guid enrollmentId, Guid studentId, Guid courseSectionId)
    {
        EnrollmentId = enrollmentId;
        StudentId = studentId;
        CourseSectionId = courseSectionId;
        IsLocked = false;
    }

    /// <summary>K-12: the marks follow a pupil who moves to another class of the same grade.</summary>
    public void MoveToSection(Guid courseSectionId)
    {
        CourseSectionId = courseSectionId;
        MarkUpdated();
    }

    public void UpdateScores(decimal continuousScore, decimal examScore)
    {
        if (IsLocked)
            throw new InvalidOperationException("Cannot modify grades: Grade record has been locked and submitted to the Registrar.");

        ValidateComponents(continuousScore, examScore);

        ContinuousAssessmentScore = Math.Round(continuousScore, 2);
        ExamScore = Math.Round(examScore, 2);
        FinalScore = Math.Round(ContinuousAssessmentScore + ExamScore, 2);

        (FinalLetterGrade, GradePoints) = CalculateScale(FinalScore);
        MarkUpdated();
    }

    /// <summary>
    /// K-12: the subject mark is the total of its assessments, out of 100. Schools have no letter grades or GPA, so the letter
    /// stays empty and the points stay 0 (nothing in a school reads them).
    /// </summary>
    public void SetSchoolMark(decimal total)
    {
        if (IsLocked)
            throw new InvalidOperationException("These marks have been submitted. Ask for a mark change instead.");
        ApplySchoolMark(total, null);
    }

    /// <summary>K-12 kindergarten: sets the description for the learning area.</summary>
    public void SetDescriptor(DescriptiveResult? descriptor)
    {
        if (IsLocked)
            throw new InvalidOperationException("These results have been submitted. Ask for a change instead.");
        ApplySchoolMark(0m, descriptor);
    }

    /// <summary>K-12: an approved mark change, applied after submission.</summary>
    public void ApplySchoolCorrection(decimal total, DescriptiveResult? descriptor) => ApplySchoolMark(total, descriptor);

    private void ApplySchoolMark(decimal total, DescriptiveResult? descriptor)
    {
        if (total < 0 || total > 100)
            throw new ArgumentOutOfRangeException(nameof(total), "A subject mark must be between 0 and 100.");
        ContinuousAssessmentScore = 0m;
        ExamScore = 0m;
        FinalScore = Math.Round(total, 2);
        FinalLetterGrade = string.Empty;
        GradePoints = 0m;
        Descriptor = descriptor;
        MarkUpdated();
    }

    public void SubmitToRegistrar()
    {
        IsLocked = true;
        SubmittedToRegistrarAtUtc = DateTime.UtcNow;
        MarkUpdated();
    }

    public void ApproveByRegistrar()
    {
        ApprovedByRegistrarAtUtc = DateTime.UtcNow;
        MarkUpdated();
    }

    /// <summary>Continuous assessment is worth 40 points and the final exam 60, so a final score can never exceed 100.</summary>
    public const decimal MaxContinuous = 40m;
    public const decimal MaxExam = 60m;

    public static void ValidateComponents(decimal continuousScore, decimal examScore)
    {
        if (continuousScore < 0 || continuousScore > MaxContinuous)
            throw new ArgumentOutOfRangeException(nameof(continuousScore), $"Continuous assessment must be between 0 and {MaxContinuous:0}.");
        if (examScore < 0 || examScore > MaxExam)
            throw new ArgumentOutOfRangeException(nameof(examScore), $"Exam score must be between 0 and {MaxExam:0}.");
    }

    public void ApplyGradeCorrection(decimal newContinuousScore, decimal newExamScore)
    {
        ValidateComponents(newContinuousScore, newExamScore);
        ContinuousAssessmentScore = Math.Round(newContinuousScore, 2);
        ExamScore = Math.Round(newExamScore, 2);
        FinalScore = Math.Round(ContinuousAssessmentScore + ExamScore, 2);

        (FinalLetterGrade, GradePoints) = CalculateScale(FinalScore);
        MarkUpdated();
    }

    /// <summary>Grade points for a letter grade on the institution scale (unknown letters count as an F).</summary>
    public static decimal PointsForLetter(string letter) =>
        letter.Trim().ToUpperInvariant() switch
        {
            "A+" or "A" => 4.00m,
            "A-" => 3.75m,
            "B+" => 3.50m,
            "B" => 3.00m,
            "B-" => 2.75m,
            "C+" => 2.50m,
            "C" => 2.00m,
            "C-" => 1.75m,
            "D" => 1.00m,
            _ => 0.00m
        };

    public static (string Letter, decimal Points) CalculateScale(decimal totalScore) =>
        totalScore switch
        {
            >= 90m => ("A+", 4.00m),
            >= 85m => ("A", 4.00m),
            >= 80m => ("A-", 3.75m),
            >= 75m => ("B+", 3.50m),
            >= 70m => ("B", 3.00m),
            >= 65m => ("B-", 2.75m),
            >= 60m => ("C+", 2.50m),
            >= 55m => ("C", 2.00m),
            >= 50m => ("C-", 1.75m),
            >= 45m => ("D", 1.00m),
            _ => ("F", 0.00m)
        };
}

public class GradeChangeRequest : BaseEntity
{
    public Guid GradeRecordId { get; private set; }
    public GradeRecord GradeRecord { get; private set; } = null!;

    public Guid TeacherId { get; private set; }
    public User Teacher { get; private set; } = null!;

    public decimal OldScore { get; private set; }
    public decimal NewScore { get; private set; }
    /// <summary>The proposed split, so an approved correction applies exactly what the teacher proposed.</summary>
    public decimal NewContinuousScore { get; private set; }
    public decimal NewExamScore { get; private set; }
    public string OldGrade { get; private set; } = string.Empty;
    public string NewGrade { get; private set; } = string.Empty;
    public string Justification { get; private set; } = string.Empty;
    /// <summary>K-12: the proposed mark for each assessment (and the kindergarten description), as JSON. Null for a university change.</summary>
    public string? ProposedMarksJson { get; private set; }

    public ApprovalStatus Status { get; private set; } = ApprovalStatus.Pending;
    public Guid? ReviewedByUserId { get; private set; }
    public User? ReviewedByUser { get; private set; }
    public DateTime? ReviewedAtUtc { get; private set; }
    public string? ReviewerNotes { get; private set; }

    private GradeChangeRequest() { }

    public GradeChangeRequest(
        Guid gradeRecordId,
        Guid teacherId,
        decimal oldScore,
        decimal newScore,
        string oldGrade,
        string newGrade,
        string justification,
        decimal newContinuousScore = 0m,
        decimal newExamScore = 0m)
    {
        NewContinuousScore = newContinuousScore;
        NewExamScore = newExamScore;
        GradeRecordId = gradeRecordId;
        TeacherId = teacherId;
        OldScore = oldScore;
        NewScore = newScore;
        OldGrade = oldGrade.Trim();
        NewGrade = newGrade.Trim();
        Justification = justification.Trim();
        Status = ApprovalStatus.Pending;
    }

    /// <summary>K-12: a change to submitted marks, proposed per assessment.</summary>
    public static GradeChangeRequest ForSchoolMarks(Guid gradeRecordId, Guid teacherId, decimal oldScore, decimal newScore,
        string oldText, string newText, string justification, string proposedMarksJson) =>
        new(gradeRecordId, teacherId, oldScore, newScore, oldText, newText, justification) { ProposedMarksJson = proposedMarksJson };

    public void Approve(Guid reviewerId, string? notes)
    {
        Status = ApprovalStatus.Approved;
        ReviewedByUserId = reviewerId;
        ReviewedAtUtc = DateTime.UtcNow;
        ReviewerNotes = notes?.Trim();
        MarkUpdated();
    }

    public void Reject(Guid reviewerId, string notes)
    {
        Status = ApprovalStatus.Rejected;
        ReviewedByUserId = reviewerId;
        ReviewedAtUtc = DateTime.UtcNow;
        ReviewerNotes = notes.Trim();
        MarkUpdated();
    }
}
