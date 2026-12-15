namespace SMS.Domain.Entities.Academics;

/// <summary>
/// An anonymous end-of-course response. It deliberately holds no student or enrollment reference and only a calendar date,
/// so it cannot be traced back to who wrote it; <see cref="EvaluationSubmission"/> separately records that a student has answered.
/// </summary>
public class CourseEvaluation
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid CourseSectionId { get; private set; }
    public Guid? InstructorUserId { get; private set; }
    public DateOnly SubmittedOn { get; private set; }
    public int Clarity { get; private set; }
    public int Organization { get; private set; }
    public int FairAssessment { get; private set; }
    public int Support { get; private set; }
    public int Overall { get; private set; }
    public string? Comment { get; private set; }

    private CourseEvaluation() { }

    public CourseEvaluation(Guid courseSectionId, Guid? instructorUserId, int clarity, int organization, int fairAssessment,
        int support, int overall, string? comment)
    {
        CourseSectionId = courseSectionId;
        InstructorUserId = instructorUserId;
        SubmittedOn = DateOnly.FromDateTime(DateTime.UtcNow);
        Clarity = clarity;
        Organization = organization;
        FairAssessment = fairAssessment;
        Support = support;
        Overall = overall;
        Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
    }
}

/// <summary>Proof that an enrollment has been evaluated (one per enrollment). Never links to the response itself.</summary>
public class EvaluationSubmission
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid EnrollmentId { get; private set; }

    private EvaluationSubmission() { }
    public EvaluationSubmission(Guid enrollmentId) => EnrollmentId = enrollmentId;
}
