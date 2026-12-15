using SMS.Domain.Common;
using SMS.Domain.Entities.Security;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;

namespace SMS.Domain.Entities.Exams;

public class ExamQuestion : BaseEntity
{
    public Guid ExamId { get; private set; }
    public Exam Exam { get; private set; } = null!;

    public int QuestionNumber { get; private set; }
    public string QuestionTextHtml { get; private set; } = string.Empty;
    public QuestionType QuestionType { get; private set; }
    public decimal Points { get; private set; }

    public ICollection<ExamQuestionOption> Options { get; private set; } = new List<ExamQuestionOption>();

    private ExamQuestion() { }

    public ExamQuestion(Guid examId, int questionNumber, string questionTextHtml, QuestionType questionType, decimal points)
    {
        ExamId = examId;
        QuestionNumber = questionNumber;
        QuestionTextHtml = questionTextHtml.Trim();
        QuestionType = questionType;
        Points = points;
    }
}

public class ExamQuestionOption : BaseEntity
{
    public Guid QuestionId { get; private set; }
    public ExamQuestion Question { get; private set; } = null!;

    public string OptionTextHtml { get; private set; } = string.Empty;
    public bool IsCorrect { get; private set; }
    public int DisplayOrder { get; private set; }

    private ExamQuestionOption() { }

    public ExamQuestionOption(Guid questionId, string optionTextHtml, bool isCorrect, int displayOrder)
    {
        QuestionId = questionId;
        OptionTextHtml = optionTextHtml.Trim();
        IsCorrect = isCorrect;
        DisplayOrder = displayOrder;
    }
}

public class ExamSitting : BaseEntity, IConcurrencyAware
{
    public Guid ExamId { get; private set; }
    public Exam Exam { get; private set; } = null!;

    public Guid StudentId { get; private set; }
    public Student Student { get; private set; } = null!;

    public DateTime StartedAtUtc { get; private set; }
    public DateTime ServerDeadlineUtc { get; private set; }
    public DateTime? SubmittedAtUtc { get; private set; }
    public ExamSittingStatus Status { get; private set; } = ExamSittingStatus.InProgress;
    public decimal TotalScoreEarned { get; private set; } = 0m;
    public byte[] RowVersion { get; set; } = [];

    public ICollection<ExamAnswer> Answers { get; private set; } = new List<ExamAnswer>();

    private ExamSitting() { }

    public ExamSitting(Guid examId, Guid studentId, int durationMinutes, DateTime currentUtc)
    {
        ExamId = examId;
        StudentId = studentId;
        StartedAtUtc = currentUtc;
        ServerDeadlineUtc = currentUtc.AddMinutes(durationMinutes);
        Status = ExamSittingStatus.InProgress;
        TotalScoreEarned = 0m;
    }

    public bool IsExpired(DateTime currentUtc) =>
        currentUtc > ServerDeadlineUtc.AddSeconds(30); // 30 sec grace period for network latency

    public void Submit(DateTime currentUtc, bool isAutoSubmitted)
    {
        if (Status != ExamSittingStatus.InProgress)
            throw new InvalidOperationException($"Exam sitting is already finalized with status: {Status}.");

        SubmittedAtUtc = currentUtc;
        Status = isAutoSubmitted ? ExamSittingStatus.AutoSubmitted : ExamSittingStatus.ManuallySubmitted;
        MarkUpdated();
    }

    public void UpdateScore(decimal totalScore)
    {
        TotalScoreEarned = Math.Round(totalScore, 2);
        MarkUpdated();
    }
}

public class ExamAnswer : BaseEntity
{
    public Guid ExamSittingId { get; private set; }
    public ExamSitting ExamSitting { get; private set; } = null!;

    public Guid QuestionId { get; private set; }
    public ExamQuestion Question { get; private set; } = null!;

    public Guid? SelectedOptionId { get; private set; }
    public ExamQuestionOption? SelectedOption { get; private set; }

    public string? StudentResponseText { get; private set; }
    public decimal PointsAwarded { get; private set; } = 0m;
    public Guid? GradedByUserId { get; private set; }
    public User? GradedByUser { get; private set; }
    public string? Comments { get; private set; }

    private ExamAnswer() { }

    public ExamAnswer(Guid examSittingId, Guid questionId, Guid? selectedOptionId, string? studentResponseText)
    {
        ExamSittingId = examSittingId;
        QuestionId = questionId;
        SelectedOptionId = selectedOptionId;
        StudentResponseText = studentResponseText?.Trim();
        PointsAwarded = 0m;
    }

    public void AwardPoints(decimal points, Guid? gradedByUserId, string? comments = null)
    {
        PointsAwarded = Math.Round(points, 2);
        GradedByUserId = gradedByUserId;
        Comments = comments?.Trim();
        MarkUpdated();
    }
}
