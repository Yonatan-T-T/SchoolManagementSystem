using SMS.Domain.Common;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Enums;

namespace SMS.Domain.Entities.Exams;

public class Exam : BaseEntity
{
    public Guid CourseSectionId { get; private set; }
    public CourseSection CourseSection { get; private set; } = null!;

    public string Title { get; private set; } = string.Empty;
    public string DescriptionHtml { get; private set; } = string.Empty;
    public int DurationMinutes { get; private set; }
    public DateTime StartWindowUtc { get; private set; }
    public DateTime EndWindowUtc { get; private set; }
    public decimal TotalMarks { get; private set; }
    public decimal PassMarks { get; private set; }
    public bool RandomizeQuestions { get; private set; }
    public bool IsPublished { get; private set; } = false;

    public ICollection<ExamQuestion> Questions { get; private set; } = new List<ExamQuestion>();
    public ICollection<ExamSitting> Sittings { get; private set; } = new List<ExamSitting>();

    private Exam() { }

    public Exam(
        Guid courseSectionId,
        string title,
        string descriptionHtml,
        int durationMinutes,
        DateTime startWindowUtc,
        DateTime endWindowUtc,
        decimal totalMarks,
        decimal passMarks,
        bool randomizeQuestions = true)
    {
        if (endWindowUtc <= startWindowUtc)
            throw new ArgumentException("Exam EndWindow must be after StartWindow.");
        if (durationMinutes <= 0)
            throw new ArgumentException("Duration must be greater than 0 minutes.");

        CourseSectionId = courseSectionId;
        Title = title.Trim();
        DescriptionHtml = descriptionHtml.Trim();
        DurationMinutes = durationMinutes;
        StartWindowUtc = startWindowUtc;
        EndWindowUtc = endWindowUtc;
        TotalMarks = totalMarks;
        PassMarks = passMarks;
        RandomizeQuestions = randomizeQuestions;
        IsPublished = false;
    }

    public bool CanStart(DateTime currentUtc) =>
        IsPublished && currentUtc >= StartWindowUtc && currentUtc <= EndWindowUtc;

    public void Publish()
    {
        IsPublished = true;
        MarkUpdated();
    }

    public void Unpublish()
    {
        IsPublished = false;
        MarkUpdated();
    }

    public void Update(
        string title,
        string descriptionHtml,
        int durationMinutes,
        DateTime startWindow,
        DateTime endWindow,
        decimal totalMarks,
        decimal passMarks,
        bool randomize)
    {
        if (endWindow <= startWindow)
            throw new ArgumentException("Exam EndWindow must be after StartWindow.");

        Title = title.Trim();
        DescriptionHtml = descriptionHtml.Trim();
        DurationMinutes = durationMinutes;
        StartWindowUtc = startWindow;
        EndWindowUtc = endWindow;
        TotalMarks = totalMarks;
        PassMarks = passMarks;
        RandomizeQuestions = randomize;
        MarkUpdated();
    }
}
