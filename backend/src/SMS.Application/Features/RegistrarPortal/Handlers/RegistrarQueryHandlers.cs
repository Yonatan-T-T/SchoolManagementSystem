using System.Security.Cryptography;
using System.Text;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.RegistrarPortal.DTOs;
using SMS.Application.Features.RegistrarPortal.Queries;
using SMS.Domain.Enums;

namespace SMS.Application.Features.RegistrarPortal.Handlers;

public class RegistrarQueryHandlers :
    IRequestHandler<GetAllStudentsQuery, List<StudentSummaryDto>>,
    IRequestHandler<CountStudentsQuery, int>,
    IRequestHandler<GetStudentByIdQuery, StudentSummaryDto>,
    IRequestHandler<GetAllCoursesQuery, List<CourseDetailDto>>,
    IRequestHandler<GetActiveSemestersQuery, List<SemesterDetailDto>>,
    IRequestHandler<GetPendingGradeChangeRequestsQuery, SMS.Application.Common.Paged<PendingGradeChangeDto>>,
    IRequestHandler<IssueEnrollmentVerificationLetterQuery, EnrollmentVerificationLetterDto>
{
    private readonly ISMSDbContext _dbContext;

    public RegistrarQueryHandlers(ISMSDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    private IQueryable<Domain.Entities.Students.Student> FilteredStudents(string? searchTerm, Guid? programId, AcademicStanding? standing)
    {
        var query = _dbContext.Students.AsNoTracking().AsQueryable();
        if (programId.HasValue) query = query.Where(s => s.ProgramId == programId.Value);
        if (standing.HasValue) query = query.Where(s => s.AcademicStanding == standing.Value);
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            string term = searchTerm.Trim().ToLowerInvariant();
            query = query.Where(s =>
                s.StudentIdNumber.ToLower().Contains(term) ||
                s.User.FirstName.ToLower().Contains(term) ||
                s.User.LastName.ToLower().Contains(term) ||
                (s.User.Email != null && s.User.Email.Contains(term)));
        }
        return query;
    }

    public async Task<int> Handle(CountStudentsQuery request, CancellationToken cancellationToken) =>
        await FilteredStudents(request.SearchTerm, request.ProgramId, request.Standing).CountAsync(cancellationToken);

    public async Task<List<StudentSummaryDto>> Handle(GetAllStudentsQuery request, CancellationToken cancellationToken)
    {
        var query = FilteredStudents(request.SearchTerm, request.ProgramId, request.Standing)
            .OrderBy(s => s.StudentIdNumber).AsQueryable();
        if (request.Skip is > 0) query = query.Skip(request.Skip.Value);
        if (request.Take is > 0) query = query.Take(request.Take.Value);

        return await query
            .Select(s => new StudentSummaryDto(
                s.Id,
                s.UserId,
                s.StudentIdNumber,
                s.User.FullName,
                s.User.Email,
                s.Program.Name,
                s.Program.Department.Name,
                s.AcademicStanding,
                s.CumulativeGpa,
                s.TotalCreditsEarned,
                s.HasActiveFinancialHold,
                s.HasActiveAcademicHold,
                s.AdmissionDate))
            .ToListAsync(cancellationToken);
    }

    public async Task<StudentSummaryDto> Handle(GetStudentByIdQuery request, CancellationToken cancellationToken)
    {
        var student = await _dbContext.Students
            .AsNoTracking()
            .Include(s => s.User)
            .Include(s => s.Program)
                .ThenInclude(p => p.Department)
            .FirstOrDefaultAsync(s => s.Id == request.StudentId, cancellationToken);

        if (student == null)
            throw new KeyNotFoundException($"Student with ID {request.StudentId} not found.");

        return new StudentSummaryDto(
            student.Id,
            student.UserId,
            student.StudentIdNumber,
            student.User.FullName,
            student.User.Email,
            student.Program.Name,
            student.Program.Department.Name,
            student.AcademicStanding,
            student.CumulativeGpa,
            student.TotalCreditsEarned,
            student.HasActiveFinancialHold,
            student.HasActiveAcademicHold,
            student.AdmissionDate);
    }

    public async Task<List<CourseDetailDto>> Handle(GetAllCoursesQuery request, CancellationToken cancellationToken)
    {
        var query = _dbContext.Courses
            .AsNoTracking()
            .Include(c => c.Department)
            .Include(c => c.Prerequisites)
                .ThenInclude(p => p.PrerequisiteCourse)
            .AsQueryable();

        if (request.DepartmentId.HasValue)
        {
            query = query.Where(c => c.DepartmentId == request.DepartmentId.Value);
        }

        return await query
            .OrderBy(c => c.Code)
            .Select(c => new CourseDetailDto(
                c.Id,
                c.Code,
                c.Title,
                c.Description,
                c.Credits,
                c.LectureHours,
                c.LabHours,
                c.HasLabFee,
                c.Department.Name,
                c.Prerequisites.Select(p => new CoursePrerequisiteDetailDto(
                    p.PrerequisiteCourseId,
                    p.PrerequisiteCourse.Code,
                    p.PrerequisiteCourse.Title,
                    p.Type,
                    p.MinimumGrade)).ToList()))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<SemesterDetailDto>> Handle(GetActiveSemestersQuery request, CancellationToken cancellationToken)
    {
        return await _dbContext.Semesters
            .AsNoTracking()
            .OrderByDescending(s => s.StartDate)
            .Select(s => new SemesterDetailDto(
                s.Id,
                s.Name,
                s.Term,
                s.StartDate,
                s.EndDate,
                s.RegistrationStartDateUtc,
                s.RegistrationEndDateUtc,
                s.AddDropDeadlineUtc,
                s.GradeSubmissionDeadlineUtc,
                s.IsCurrent))
            .ToListAsync(cancellationToken);
    }

    public async Task<SMS.Application.Common.Paged<PendingGradeChangeDto>> Handle(GetPendingGradeChangeRequestsQuery request, CancellationToken cancellationToken)
    {
        var query = _dbContext.GradeChangeRequests
            .AsNoTracking()
            .Include(gcr => gcr.Teacher)
            .Include(gcr => gcr.GradeRecord)
                .ThenInclude(gr => gr.Student)
                    .ThenInclude(s => s.User)
            .Include(gcr => gcr.GradeRecord)
                .ThenInclude(gr => gr.CourseSection)
                    .ThenInclude(cs => cs.Course)
            .Where(gcr => gcr.Status == ApprovalStatus.Pending)
            .OrderBy(gcr => gcr.CreatedAtUtc).ThenBy(gcr => gcr.Id)
            .Select(gcr => new PendingGradeChangeDto(
                gcr.Id,
                gcr.GradeRecordId,
                gcr.GradeRecord.Student.StudentIdNumber,
                gcr.GradeRecord.Student.User.FullName,
                gcr.GradeRecord.CourseSection.Course.Code,
                gcr.GradeRecord.CourseSection.SectionNumber,
                gcr.Teacher.FullName,
                gcr.OldScore,
                gcr.NewScore,
                gcr.OldGrade,
                gcr.NewGrade,
                gcr.Justification,
                gcr.CreatedAtUtc));
        return await SMS.Application.Common.PagingExtensions.ToPagedAsync(query, request.Page, cancellationToken);
    }

    public async Task<EnrollmentVerificationLetterDto> Handle(IssueEnrollmentVerificationLetterQuery request, CancellationToken cancellationToken)
    {
        var student = await _dbContext.Students
            .Include(s => s.User)
            .Include(s => s.Program)
            .Include(s => s.CurrentSemester)
            .FirstOrDefaultAsync(s => s.Id == request.StudentId, cancellationToken);

        if (student == null)
            throw new KeyNotFoundException("Student not found.");

        string refNumber = "VER-" + DateTime.UtcNow.Year + "-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        string rawSignature = $"{student.Id}:{student.StudentIdNumber}:{DateTime.UtcNow:yyyyMMdd}:{student.Program.Name}";
        using var sha = SHA256.Create();
        string hash = Convert.ToHexString(sha.ComputeHash(Encoding.UTF8.GetBytes(rawSignature))).ToLowerInvariant();

        return new EnrollmentVerificationLetterDto(
            refNumber,
            DateTime.UtcNow,
            student.StudentIdNumber,
            student.User.FullName,
            student.Program.Name,
            student.Program.DegreeType,
            student.CurrentSemester?.Name ?? "Current Academic Term",
            student.AcademicStanding,
            student.CumulativeGpa,
            student.TotalCreditsEarned,
            $"https://verify.university.edu/letter/{refNumber}",
            hash);
    }
}
