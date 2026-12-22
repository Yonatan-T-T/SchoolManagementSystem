using System.Globalization;
using System.Text;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Interfaces;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;

namespace SMS.Application.Features.Reports;

/// <summary>Every report is a plain table so one screen and one CSV exporter serve them all.</summary>
public record ReportTable(string Key, string Title, string Description, List<string> Columns, List<List<string>> Rows);
public record ReportInfoDto(string Key, string Title, string Description, bool NeedsSemester);

public record ListReportsQuery : IRequest<List<ReportInfoDto>>;
public record RunReportQuery(string Key, Guid? SemesterId) : IRequest<ReportTable>;

public static class Csv
{
    /// <summary>Quotes cells, and defuses spreadsheet formulas (a cell starting with = + - @ would otherwise execute in Excel).</summary>
    public static string Render(ReportTable t)
    {
        static string Cell(string v)
        {
            if (v.Length > 0 && "=+-@\t\r".Contains(v[0])) v = "'" + v;
            return "\"" + v.Replace("\"", "\"\"") + "\"";
        }
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", t.Columns.Select(Cell)));
        foreach (var row in t.Rows) sb.AppendLine(string.Join(",", row.Select(Cell)));
        return sb.ToString();
    }
}

public class ReportHandlers :
    IRequestHandler<ListReportsQuery, List<ReportInfoDto>>,
    IRequestHandler<RunReportQuery, ReportTable>
{
    public const double LowAttendanceThreshold = 75.0;

    private static readonly ReportInfoDto[] Catalog =
    {
        new("enrollment", "Enrollment by program", "Students, course enrollments and registered credits per program for a semester.", true),
        new("standing", "Academic standing", "Students per program by standing, with average cumulative GPA.", false),
        new("grades", "Grade distribution", "Letter-grade counts, pass rate and average score for every section of a semester.", true),
        new("attendance", "Low attendance", $"Students attending below {LowAttendanceThreshold:0}% of recorded sessions in a semester.", true),
        new("admissions", "Admissions funnel", "Applications per program by status.", false),
        new("graduation", "Graduation", "Conferred degrees and pending applications per program.", false),
    };

    private readonly ISMSDbContext _db;
    private readonly SMS.Application.Common.Institution.IInstitutionSettingsProvider? _institution;
    public ReportHandlers(ISMSDbContext db, SMS.Application.Common.Institution.IInstitutionSettingsProvider? institution = null)
    {
        _db = db;
        _institution = institution;
    }

    public Task<List<ReportInfoDto>> Handle(ListReportsQuery r, CancellationToken ct) => Task.FromResult(Catalog.ToList());

    private static string N(decimal v) => v.ToString("0.00", CultureInfo.InvariantCulture);
    private static string N(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);

    public async Task<ReportTable> Handle(RunReportQuery r, CancellationToken ct)
    {
        var info = Catalog.FirstOrDefault(c => c.Key == r.Key) ?? throw new KeyNotFoundException("Unknown report.");
        Guid? semesterId = r.SemesterId;
        if (info.NeedsSemester && semesterId == null)
            semesterId = await _db.Semesters.AsNoTracking().Where(s => s.IsCurrent).Select(s => (Guid?)s.Id).FirstOrDefaultAsync(ct);
        if (info.NeedsSemester && semesterId == null)
            throw new InvalidOperationException("Choose a semester for this report.");

        return r.Key switch
        {
            "enrollment" => await Enrollment(info, semesterId!.Value, ct),
            "standing" => await Standing(info, ct),
            "grades" => await Grades(info, semesterId!.Value, ct),
            "attendance" => await Attendance(info, semesterId!.Value, ct),
            "admissions" => await Admissions(info, ct),
            _ => await Graduation(info, ct),
        };
    }

    private async Task<ReportTable> Enrollment(ReportInfoDto i, Guid semesterId, CancellationToken ct)
    {
        var programs = await _db.Programs.AsNoTracking().OrderBy(p => p.Code).ToListAsync(ct);
        var rows = await _db.Enrollments.AsNoTracking()
            .Where(e => e.CourseSection.SemesterId == semesterId && e.Status == EnrollmentStatus.Enrolled)
            .Select(e => new { e.Student.ProgramId, e.StudentId, e.CourseSection.Course.Credits }).ToListAsync(ct);
        var data = programs.Select(p =>
        {
            var mine = rows.Where(x => x.ProgramId == p.Id).ToList();
            return new List<string> { p.Code, p.Name, mine.Select(x => x.StudentId).Distinct().Count().ToString(), mine.Count.ToString(), mine.Sum(x => x.Credits).ToString() };
        }).ToList();
        return new ReportTable(i.Key, i.Title, i.Description, new() { "Code", "Program", "Students", "Enrollments", "Credits registered" }, data);
    }

    private async Task<ReportTable> Standing(ReportInfoDto i, CancellationToken ct)
    {
        var programs = await _db.Programs.AsNoTracking().OrderBy(p => p.Code).ToListAsync(ct);
        var students = await _db.Students.AsNoTracking().Select(s => new { s.ProgramId, s.AcademicStanding, s.CumulativeGpa, s.GraduationDate }).ToListAsync(ct);
        var data = programs.Select(p =>
        {
            var mine = students.Where(s => s.ProgramId == p.Id && s.GraduationDate == null).ToList();
            int C(AcademicStanding st) => mine.Count(s => s.AcademicStanding == st);
            return new List<string> { p.Code, p.Name, mine.Count.ToString(), C(AcademicStanding.GoodStanding).ToString(),
                C(AcademicStanding.AcademicProbation).ToString(), C(AcademicStanding.Suspended).ToString(), C(AcademicStanding.Dismissed).ToString(),
                mine.Count == 0 ? "—" : N(mine.Average(s => s.CumulativeGpa)) };
        }).ToList();
        return new ReportTable(i.Key, i.Title, i.Description, new() { "Code", "Program", "Active students", "Good standing", "Probation", "Suspended", "Dismissed", "Average GPA" }, data);
    }

    private async Task<ReportTable> Grades(ReportInfoDto i, Guid semesterId, CancellationToken ct)
    {
        var sections = await _db.CourseSections.AsNoTracking().Include(s => s.Course).Include(s => s.Instructor)
            .Where(s => s.SemesterId == semesterId).OrderBy(s => s.Course.Code).ThenBy(s => s.SectionNumber).ToListAsync(ct);
        var grades = await _db.GradeRecords.AsNoTracking().Where(g => g.CourseSection.SemesterId == semesterId && g.ApprovedByRegistrarAtUtc != null)
            .Select(g => new { g.CourseSectionId, g.FinalLetterGrade, g.FinalScore, g.GradePoints }).ToListAsync(ct);
        var settings = _institution == null ? null : await _institution.GetAsync(ct);
        if (settings?.Mode == InstitutionMode.K12)
        {
            // A school has no letter grades: marks out of 100, a pass at the school's pass mark. Kindergarten descriptions have no mark.
            var schoolRows = sections.Select(s =>
            {
                var g = grades.Where(x => x.CourseSectionId == s.Id).ToList();
                int passed = g.Count(x => x.FinalScore >= settings.PromotionPassMark);
                return new List<string> { s.Course.Code, s.SectionNumber, s.Instructor?.FullName ?? "TBA", g.Count.ToString(), passed.ToString(),
                    g.Count == 0 ? "—" : $"{100.0 * passed / g.Count:0}%",
                    g.Count == 0 ? "—" : N(g.Average(x => x.FinalScore)),
                    g.Count == 0 ? "—" : N(g.Max(x => x.FinalScore)),
                    g.Count == 0 ? "—" : N(g.Min(x => x.FinalScore)) };
            }).ToList();
            return new ReportTable(i.Key, "Marks by subject class", $"Approved marks for every subject class of the semester; a mark of {N(settings.PromotionPassMark)} or more is a pass.",
                new() { "Subject", "Class", "Teacher", "Marked", "Passed", "Pass rate", "Average mark", "Highest", "Lowest" }, schoolRows);
        }
        var data = sections.Select(s =>
        {
            var g = grades.Where(x => x.CourseSectionId == s.Id).ToList();
            int L(char c) => g.Count(x => x.FinalLetterGrade.StartsWith(c));
            return new List<string> { s.Course.Code, s.SectionNumber, s.Instructor?.FullName ?? "TBA", g.Count.ToString(),
                L('A').ToString(), L('B').ToString(), L('C').ToString(), L('D').ToString(), L('F').ToString(),
                g.Count == 0 ? "—" : $"{100.0 * g.Count(x => x.GradePoints > 0m) / g.Count:0}%",
                g.Count == 0 ? "—" : N(g.Average(x => x.FinalScore)) };
        }).ToList();
        return new ReportTable(i.Key, i.Title, i.Description, new() { "Course", "Section", "Instructor", "Graded", "A", "B", "C", "D", "F", "Pass rate", "Average score" }, data);
    }

    private async Task<ReportTable> Attendance(ReportInfoDto i, Guid semesterId, CancellationToken ct)
    {
        var recs = await _db.AttendanceRecords.AsNoTracking().Where(a => _db.CourseSections.Any(s => s.Id == a.CourseSectionId && s.SemesterId == semesterId))
            .Select(a => new { a.StudentId, a.CourseSectionId, a.Status }).ToListAsync(ct);
        var rows = recs.GroupBy(a => new { a.StudentId, a.CourseSectionId }).Select(g =>
        {
            int excused = g.Count(x => x.Status == AttendanceStatus.Excused);
            int counted = g.Count() - excused;
            int attended = g.Count(x => x.Status is AttendanceStatus.Present or AttendanceStatus.Late);
            return new { g.Key.StudentId, g.Key.CourseSectionId, Sessions = g.Count(), Absent = g.Count(x => x.Status == AttendanceStatus.Absent),
                Pct = counted <= 0 ? 100.0 : 100.0 * attended / counted };
        }).Where(x => x.Pct < LowAttendanceThreshold).OrderBy(x => x.Pct).Take(500).ToList();

        var studentIds = rows.Select(x => x.StudentId).Distinct().ToList();
        var students = await _db.Students.AsNoTracking().Include(s => s.User).Where(s => studentIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);
        var sectionIds = rows.Select(x => x.CourseSectionId).Distinct().ToList();
        var sections = await _db.CourseSections.AsNoTracking().Include(s => s.Course).Where(s => sectionIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);
        var data = rows.Select(x => new List<string> { students[x.StudentId].StudentIdNumber, students[x.StudentId].User.FullName,
            sections[x.CourseSectionId].Course.Code + "-" + sections[x.CourseSectionId].SectionNumber, x.Sessions.ToString(), x.Absent.ToString(), $"{x.Pct:0}%" }).ToList();
        return new ReportTable(i.Key, i.Title, i.Description, new() { "Student no.", "Student", "Section", "Sessions", "Absent", "Attendance" }, data);
    }

    private async Task<ReportTable> Admissions(ReportInfoDto i, CancellationToken ct)
    {
        var programs = await _db.Programs.AsNoTracking().OrderBy(p => p.Code).ToListAsync(ct);
        var apps = await _db.AdmissionApplications.AsNoTracking().Select(a => new { a.ProgramId, a.Status }).ToListAsync(ct);
        var data = programs.Select(p =>
        {
            var mine = apps.Where(a => a.ProgramId == p.Id).ToList();
            int C(AdmissionStatus s) => mine.Count(a => a.Status == s);
            return new List<string> { p.Code, p.Name, mine.Count.ToString(), C(AdmissionStatus.Submitted).ToString(), C(AdmissionStatus.UnderReview).ToString(),
                C(AdmissionStatus.Accepted).ToString(), C(AdmissionStatus.Enrolled).ToString(), C(AdmissionStatus.Rejected).ToString(),
                mine.Count == 0 ? "—" : $"{100.0 * (C(AdmissionStatus.Accepted) + C(AdmissionStatus.Enrolled)) / mine.Count:0}%" };
        }).ToList();
        return new ReportTable(i.Key, i.Title, i.Description, new() { "Code", "Program", "Applications", "Submitted", "Under review", "Accepted", "Enrolled", "Rejected", "Acceptance rate" }, data);
    }

    private async Task<ReportTable> Graduation(ReportInfoDto i, CancellationToken ct)
    {
        var programs = await _db.Programs.AsNoTracking().OrderBy(p => p.Code).ToListAsync(ct);
        var graduated = await _db.Students.AsNoTracking().Where(s => s.GraduationDate != null).Select(s => s.ProgramId).ToListAsync(ct);
        var pending = await _db.GraduationApplications.AsNoTracking().Where(a => a.Status == GraduationApplicationStatus.Pending)
            .Join(_db.Students, a => a.StudentId, s => s.Id, (a, s) => s.ProgramId).ToListAsync(ct);
        var data = programs.Select(p => new List<string> { p.Code, p.Name, graduated.Count(x => x == p.Id).ToString(), pending.Count(x => x == p.Id).ToString() }).ToList();
        return new ReportTable(i.Key, i.Title, i.Description, new() { "Code", "Program", "Graduates", "Pending applications" }, data);
    }
}
