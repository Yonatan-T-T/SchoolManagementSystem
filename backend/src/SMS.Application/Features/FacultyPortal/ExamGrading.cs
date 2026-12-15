using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Notifications;
using SMS.Domain.Enums;

namespace SMS.Application.Features.FacultyPortal.ExamGrading;

public record SectionExamDto(Guid ExamId, string Title, bool IsPublished, DateTime StartWindowUtc, DateTime EndWindowUtc,
    int DurationMinutes, decimal TotalMarks, int QuestionCount, int Sittings, int AwaitingGrading);

public record ExamAnswerGradingDto(Guid AnswerId, Guid QuestionId, int QuestionNumber, string QuestionText, string QuestionType,
    decimal MaxPoints, string? Response, decimal PointsAwarded, bool NeedsGrading, string? Comments);

public record ExamSittingResultDto(Guid SittingId, Guid StudentId, string StudentIdNumber, string StudentName, string Status,
    DateTime? SubmittedAtUtc, decimal Score, decimal TotalMarks, List<ExamAnswerGradingDto> Answers);

public record ExamResultsDto(Guid ExamId, string Title, decimal TotalMarks, decimal PassMarks, List<ExamSittingResultDto> Sittings);

public record SectionAssignmentDto(Guid AssignmentId, string Title, DateTime DueDateUtc, decimal MaxScore, int Submissions, int Ungraded);
public record GetSectionAssignmentsQuery(Guid FacultyUserId, Guid CourseSectionId) : IRequest<List<SectionAssignmentDto>>;

public record GetSectionExamsQuery(Guid FacultyUserId, Guid CourseSectionId) : IRequest<List<SectionExamDto>>;
public record GetExamResultsQuery(Guid FacultyUserId, Guid ExamId) : IRequest<ExamResultsDto>;
public record GradeExamAnswerCommand(Guid FacultyUserId, Guid AnswerId, decimal Points, string? Comments) : IRequest<decimal>;
public record UnpublishExamCommand(Guid FacultyUserId, Guid ExamId) : IRequest<bool>;

public class ExamGradingHandlers :
    IRequestHandler<GetSectionAssignmentsQuery, List<SectionAssignmentDto>>,
    IRequestHandler<GetSectionExamsQuery, List<SectionExamDto>>,
    IRequestHandler<GetExamResultsQuery, ExamResultsDto>,
    IRequestHandler<GradeExamAnswerCommand, decimal>,
    IRequestHandler<UnpublishExamCommand, bool>
{
    private readonly ISMSDbContext _db;
    private readonly INotifier _notifier;

    public ExamGradingHandlers(ISMSDbContext db, INotifier notifier)
    {
        _db = db;
        _notifier = notifier;
    }

    private static bool IsWritten(QuestionType t) => t != QuestionType.MultipleChoice && t != QuestionType.TrueFalse;

    public async Task<List<SectionAssignmentDto>> Handle(GetSectionAssignmentsQuery r, CancellationToken ct)
    {
        var section = await _db.CourseSections.AsNoTracking().FirstOrDefaultAsync(s => s.Id == r.CourseSectionId, ct)
            ?? throw new KeyNotFoundException("Course section not found.");
        if (section.InstructorId != r.FacultyUserId)
            throw new ForbiddenAccessException("You are not the assigned instructor for this section.");

        return await _db.Assignments.AsNoTracking()
            .Where(a => a.CourseSectionId == r.CourseSectionId)
            .OrderByDescending(a => a.DueDateUtc)
            .Select(a => new SectionAssignmentDto(a.Id, a.Title, a.DueDateUtc, a.MaxScore,
                _db.AssignmentSubmissions.Count(x => x.AssignmentId == a.Id),
                _db.AssignmentSubmissions.Count(x => x.AssignmentId == a.Id && x.Score == null)))
            .ToListAsync(ct);
    }

    public async Task<List<SectionExamDto>> Handle(GetSectionExamsQuery r, CancellationToken ct)
    {
        var section = await _db.CourseSections.AsNoTracking().FirstOrDefaultAsync(s => s.Id == r.CourseSectionId, ct)
            ?? throw new KeyNotFoundException("Course section not found.");
        if (section.InstructorId != r.FacultyUserId)
            throw new ForbiddenAccessException("You are not the assigned instructor for this section.");

        return await _db.Exams.AsNoTracking()
            .Where(e => e.CourseSectionId == r.CourseSectionId)
            .OrderByDescending(e => e.StartWindowUtc)
            .Select(e => new SectionExamDto(e.Id, e.Title, e.IsPublished, e.StartWindowUtc, e.EndWindowUtc, e.DurationMinutes, e.TotalMarks,
                e.Questions.Count,
                e.Sittings.Count,
                e.Sittings.Count(s => s.Status != ExamSittingStatus.InProgress
                    && s.Answers.Any(a => a.GradedByUserId == null && a.Question.QuestionType != QuestionType.MultipleChoice && a.Question.QuestionType != QuestionType.TrueFalse))))
            .ToListAsync(ct);
    }

    public async Task<ExamResultsDto> Handle(GetExamResultsQuery r, CancellationToken ct)
    {
        var exam = await _db.Exams.AsNoTracking()
            .Include(e => e.CourseSection)
            .Include(e => e.Sittings).ThenInclude(s => s.Student).ThenInclude(st => st.User)
            .Include(e => e.Sittings).ThenInclude(s => s.Answers).ThenInclude(a => a.Question)
            .FirstOrDefaultAsync(e => e.Id == r.ExamId, ct)
            ?? throw new KeyNotFoundException("Exam not found.");
        if (exam.CourseSection.InstructorId != r.FacultyUserId)
            throw new ForbiddenAccessException("You are not the assigned instructor for this section.");

        var sittings = exam.Sittings.OrderBy(s => s.Student.User.LastName).Select(s => new ExamSittingResultDto(
            s.Id, s.StudentId, s.Student.StudentIdNumber, s.Student.User.FullName, s.Status.ToString(), s.SubmittedAtUtc,
            s.TotalScoreEarned, exam.TotalMarks,
            s.Answers.OrderBy(a => a.Question.QuestionNumber).Select(a => new ExamAnswerGradingDto(
                a.Id, a.QuestionId, a.Question.QuestionNumber, a.Question.QuestionTextHtml, a.Question.QuestionType.ToString(),
                a.Question.Points, a.StudentResponseText, a.PointsAwarded,
                IsWritten(a.Question.QuestionType) && a.GradedByUserId == null, a.Comments)).ToList())).ToList();

        return new ExamResultsDto(exam.Id, exam.Title, exam.TotalMarks, exam.PassMarks, sittings);
    }

    public async Task<decimal> Handle(GradeExamAnswerCommand r, CancellationToken ct)
    {
        var answer = await _db.ExamAnswers
            .Include(a => a.Question)
            .Include(a => a.ExamSitting).ThenInclude(s => s.Exam).ThenInclude(e => e.CourseSection)
            .Include(a => a.ExamSitting).ThenInclude(s => s.Answers)
            .Include(a => a.ExamSitting).ThenInclude(s => s.Student)
            .FirstOrDefaultAsync(a => a.Id == r.AnswerId, ct)
            ?? throw new KeyNotFoundException("Answer not found.");

        var sitting = answer.ExamSitting;
        if (sitting.Exam.CourseSection.InstructorId != r.FacultyUserId)
            throw new ForbiddenAccessException("You are not the assigned instructor for this section.");
        if (sitting.Status == ExamSittingStatus.InProgress)
            throw new InvalidOperationException("The student has not finished this exam yet.");
        if (r.Points < 0 || r.Points > answer.Question.Points)
            throw new InvalidOperationException($"Points must be between 0 and {answer.Question.Points}.");

        answer.AwardPoints(r.Points, r.FacultyUserId, r.Comments);
        decimal total = sitting.Answers.Sum(a => a.PointsAwarded);
        sitting.UpdateScore(total);

        bool allGraded = sitting.Answers.All(a => !IsWritten(a.Question?.QuestionType ?? QuestionType.MultipleChoice) || a.GradedByUserId != null);
        if (allGraded)
            _notifier.Notify(sitting.Student.UserId, "Exam graded", $"{sitting.Exam.Title}: {sitting.TotalScoreEarned}/{sitting.Exam.TotalMarks}.");

        await _db.SaveChangesAsync(ct);
        return sitting.TotalScoreEarned;
    }

    public async Task<bool> Handle(UnpublishExamCommand r, CancellationToken ct)
    {
        var exam = await _db.Exams.Include(e => e.CourseSection).Include(e => e.Sittings)
            .FirstOrDefaultAsync(e => e.Id == r.ExamId, ct)
            ?? throw new KeyNotFoundException("Exam not found.");
        if (exam.CourseSection.InstructorId != r.FacultyUserId)
            throw new ForbiddenAccessException("You are not the assigned instructor for this section.");
        if (exam.Sittings.Any())
            throw new InvalidOperationException("Students have already started this exam; it can no longer be unpublished.");
        exam.Unpublish();
        await _db.SaveChangesAsync(ct);
        return true;
    }
}
