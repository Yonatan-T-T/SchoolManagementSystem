using SMS.Domain.Common;

namespace SMS.Domain.Entities.Academics;

// K-12 phase C: marks out of 100 made of assessments, semester results (average, rank, days absent, conduct, comment),
// report cards and year-end promotion. Nothing here is used by a university.

/// <summary>Kindergarten results: a description per learning area instead of a mark.</summary>
public enum DescriptiveResult
{
    NeedsImprovement = 1,
    Good = 2,
    VeryGood = 3,
    Excellent = 4,
}

/// <summary>Conduct on the report card: A excellent, B very good, C good, D needs improvement.</summary>
public enum ConductGrade
{
    A = 1,
    B = 2,
    C = 3,
    D = 4,
}

public enum PromotionDecision
{
    Promoted = 1,
    PromotedOnCondition = 2,
    Repeats = 3,
    /// <summary>Grade 12 finished: the pupil has completed school.</summary>
    Completed = 4,
}

public enum ResultSheetKind
{
    Semester = 1,
    Year = 2,
}

public enum ResultSheetStatus
{
    /// <summary>With the homeroom teacher (also after the principal sends it back).</summary>
    Draft = 0,
    /// <summary>Sent to the principal.</summary>
    Submitted = 1,
    Approved = 2,
}

/// <summary>
/// One assessment of a subject in a semester, such as "Mid-semester exam" out of 20. A subject's assessments are shared by every
/// class of the grade (each grade has its own course), so a pupil who moves class keeps the same assessments and marks.
/// </summary>
public class AssessmentComponent : BaseEntity
{
    public const int MaxNameLength = 40;
    public const int MaxComponents = 10;

    public Guid CourseId { get; private set; }
    public Guid SemesterId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public decimal MaxScore { get; private set; }
    public int SortOrder { get; private set; }

    private AssessmentComponent() { }

    public AssessmentComponent(Guid courseId, Guid semesterId, string name, decimal maxScore, int sortOrder)
    {
        name = name.Trim();
        if (name.Length == 0 || name.Length > MaxNameLength) throw new ArgumentException($"An assessment name must be 1 to {MaxNameLength} characters.", nameof(name));
        if (maxScore <= 0 || maxScore > 100) throw new ArgumentOutOfRangeException(nameof(maxScore), "An assessment must be worth more than 0 and at most 100.");
        CourseId = courseId;
        SemesterId = semesterId;
        Name = name;
        MaxScore = Math.Round(maxScore, 2);
        SortOrder = sortOrder;
    }

    /// <summary>The school's starting template (question Q1): teachers can change it for their subject before marks are entered.</summary>
    public static readonly IReadOnlyList<(string Name, decimal Max)> DefaultTemplate =
    [
        ("Tests", 20m),
        ("Assignments", 10m),
        ("Mid-semester exam", 20m),
        ("Final exam", 50m),
    ];
}

/// <summary>A pupil's mark for one assessment.</summary>
public class AssessmentScore : BaseEntity
{
    public Guid GradeRecordId { get; private set; }
    public Guid AssessmentComponentId { get; private set; }
    public decimal Score { get; private set; }
    public Guid? EnteredByUserId { get; private set; }

    private AssessmentScore() { }

    public AssessmentScore(Guid gradeRecordId, Guid assessmentComponentId, decimal score, Guid? enteredByUserId)
    {
        GradeRecordId = gradeRecordId;
        AssessmentComponentId = assessmentComponentId;
        Score = Math.Round(score, 2);
        EnteredByUserId = enteredByUserId;
    }

    public void Change(decimal score, Guid? enteredByUserId)
    {
        Score = Math.Round(score, 2);
        EnteredByUserId = enteredByUserId;
        MarkUpdated();
    }
}

/// <summary>
/// The state of a class's results for a semester (Kind = Semester) or of its promotion list (Kind = Year): the homeroom
/// teacher prepares it, the principal approves it or sends it back.
/// </summary>
public class ResultSheet : BaseEntity
{
    public const int MaxNoteLength = 500;

    public Guid ClassGroupId { get; private set; }
    public ResultSheetKind Kind { get; private set; }
    /// <summary>Set for a semester sheet; null for the year's promotion sheet.</summary>
    public Guid? SemesterId { get; private set; }
    public Guid AcademicCalendarYearId { get; private set; }
    public ResultSheetStatus Status { get; private set; } = ResultSheetStatus.Draft;
    public Guid? SubmittedByUserId { get; private set; }
    public DateTime? SubmittedAtUtc { get; private set; }
    public Guid? ApprovedByUserId { get; private set; }
    public DateTime? ApprovedAtUtc { get; private set; }
    /// <summary>The principal's reason the last time the sheet was sent back.</summary>
    public string? ReturnNote { get; private set; }

    private ResultSheet() { }

    public ResultSheet(Guid classGroupId, ResultSheetKind kind, Guid? semesterId, Guid academicCalendarYearId)
    {
        if (kind == ResultSheetKind.Semester && semesterId == null) throw new ArgumentException("A semester sheet needs its semester.", nameof(semesterId));
        ClassGroupId = classGroupId;
        Kind = kind;
        SemesterId = kind == ResultSheetKind.Semester ? semesterId : null;
        AcademicCalendarYearId = academicCalendarYearId;
    }

    public void Submit(Guid userId)
    {
        if (Status != ResultSheetStatus.Draft) throw new InvalidOperationException(Status == ResultSheetStatus.Approved ? "These results are already approved." : "These results are already with the principal.");
        Status = ResultSheetStatus.Submitted;
        SubmittedByUserId = userId;
        SubmittedAtUtc = DateTime.UtcNow;
        MarkUpdated();
    }

    public void Return(Guid userId, string note)
    {
        if (Status != ResultSheetStatus.Submitted) throw new InvalidOperationException("Only results waiting for approval can be sent back.");
        Status = ResultSheetStatus.Draft;
        ReturnNote = note.Trim();
        MarkUpdated();
    }

    public void Approve(Guid userId)
    {
        if (Status != ResultSheetStatus.Submitted) throw new InvalidOperationException(Status == ResultSheetStatus.Approved ? "These results are already approved." : "The homeroom teacher has not sent these results yet.");
        Status = ResultSheetStatus.Approved;
        ApprovedByUserId = userId;
        ApprovedAtUtc = DateTime.UtcNow;
        ReturnNote = null;
        MarkUpdated();
    }
}

/// <summary>A pupil's result for a semester: what the report card shows besides the subject marks.</summary>
public class TermResult : BaseEntity
{
    public const int MaxCommentLength = 500;

    public Guid StudentId { get; private set; }
    public Guid SemesterId { get; private set; }
    public Guid ClassGroupId { get; private set; }
    /// <summary>Mean of the subject marks; null in kindergarten.</summary>
    public decimal? Average { get; private set; }
    public int? Rank { get; private set; }
    /// <summary>How many pupils were ranked.</summary>
    public int RankedOutOf { get; private set; }
    public int SubjectCount { get; private set; }
    public int DaysAbsent { get; private set; }
    public ConductGrade? Conduct { get; private set; }
    public string? Comment { get; private set; }
    /// <summary>Set when the principal approves the class's results.</summary>
    public DateTime? ApprovedAtUtc { get; private set; }

    private TermResult() { }

    public TermResult(Guid studentId, Guid semesterId, Guid classGroupId)
    {
        StudentId = studentId;
        SemesterId = semesterId;
        ClassGroupId = classGroupId;
    }

    public void SetConduct(Guid classGroupId, ConductGrade? conduct, string? comment)
    {
        ClassGroupId = classGroupId;
        Conduct = conduct;
        Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        MarkUpdated();
    }

    public void SetFigures(Guid classGroupId, decimal? average, int? rank, int rankedOutOf, int subjectCount, int daysAbsent)
    {
        ClassGroupId = classGroupId;
        Average = average;
        Rank = rank;
        RankedOutOf = rankedOutOf;
        SubjectCount = subjectCount;
        DaysAbsent = daysAbsent;
        MarkUpdated();
    }

    public void MarkApproved(DateTime approvedAtUtc)
    {
        ApprovedAtUtc = approvedAtUtc;
        MarkUpdated();
    }
}

/// <summary>A pupil's result for the school year: the year average and the promotion decision.</summary>
public class YearResult : BaseEntity
{
    public const int MaxNoteLength = 300;

    public Guid StudentId { get; private set; }
    public Guid AcademicCalendarYearId { get; private set; }
    public Guid ClassGroupId { get; private set; }
    /// <summary>The grade the pupil was in this year.</summary>
    public Guid ProgramId { get; private set; }
    public decimal? Average { get; private set; }
    public PromotionDecision ProposedDecision { get; private set; }
    public PromotionDecision Decision { get; private set; }
    public string? Note { get; private set; }
    public DateTime? ApprovedAtUtc { get; private set; }
    /// <summary>The grade the pupil moved to when the decision was applied (null if they repeat or completed school).</summary>
    public Guid? NextProgramId { get; private set; }

    private YearResult() { }

    public YearResult(Guid studentId, Guid academicCalendarYearId, Guid classGroupId, Guid programId, decimal? average, PromotionDecision proposed)
    {
        StudentId = studentId;
        AcademicCalendarYearId = academicCalendarYearId;
        ClassGroupId = classGroupId;
        ProgramId = programId;
        Average = average;
        ProposedDecision = proposed;
        Decision = proposed;
    }

    public void Refresh(Guid classGroupId, decimal? average, PromotionDecision proposed)
    {
        bool followedProposal = Decision == ProposedDecision;
        ClassGroupId = classGroupId;
        Average = average;
        ProposedDecision = proposed;
        if (followedProposal) Decision = proposed; // a teacher's own choice is kept
        MarkUpdated();
    }

    public void Decide(PromotionDecision decision, string? note)
    {
        Decision = decision;
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        MarkUpdated();
    }

    public void MarkApplied(DateTime approvedAtUtc, Guid? nextProgramId)
    {
        ApprovedAtUtc = approvedAtUtc;
        NextProgramId = nextProgramId;
        MarkUpdated();
    }
}
