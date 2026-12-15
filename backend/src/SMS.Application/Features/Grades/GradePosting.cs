using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Notifications;
using SMS.Domain.Entities.Coursework;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;

namespace SMS.Application.Features.Grades;

/// <summary>
/// How a grade becomes part of a student's record: it exists from registration, the teacher fills it in and submits it,
/// the registrar posts it, and only then do enrollments complete and GPA, credits and standing change.
/// </summary>
public static class GradePosting
{
    /// <summary>Gives every active enrollment in the section a grade record (older enrollments predate this rule).</summary>
    public static async Task EnsureRecordsAsync(ISMSDbContext db, Guid sectionId, CancellationToken ct)
    {
        var missing = await db.Enrollments
            .Where(e => e.CourseSectionId == sectionId && e.Status == EnrollmentStatus.Enrolled && !db.GradeRecords.Any(g => g.EnrollmentId == e.Id))
            .Select(e => new { e.Id, e.StudentId }).ToListAsync(ct);
        if (missing.Count == 0) return;
        foreach (var m in missing) db.GradeRecords.Add(new GradeRecord(m.Id, m.StudentId, sectionId));
        await db.SaveChangesAsync(ct);
    }

    /// <summary>A published grade completes the enrollment: any passing grade is Completed, F is Failed.</summary>
    public static async Task CompleteEnrollmentAsync(ISMSDbContext db, Guid enrollmentId, CancellationToken ct)
    {
        var e = await db.Enrollments.Include(x => x.GradeRecord).FirstOrDefaultAsync(x => x.Id == enrollmentId, ct);
        if (e?.GradeRecord == null || e.Status is EnrollmentStatus.Dropped or EnrollmentStatus.Withdrawn) return;
        e.Complete(e.GradeRecord.GradePoints > 0m);
    }

    public static async Task PostAsync(ISMSDbContext db, INotifier notifier, List<GradeRecord> posted, Guid semesterId, CancellationToken ct)
    {
        foreach (var g in posted) await CompleteEnrollmentAsync(db, g.EnrollmentId, ct);
        await db.SaveChangesAsync(ct);

        foreach (var studentId in posted.Select(g => g.StudentId).Distinct())
        {
            var student = await RecalculateStudentAsync(db, studentId, semesterId, ct);
            if (student != null)
                notifier.Notify(student.UserId, "Grades published", $"Your grades are now official. Cumulative GPA: {student.CumulativeGpa:0.00}.");
        }
    }

    /// <summary>
    /// Cumulative GPA over every posted course (repeats count each attempt), credits earned from passed courses plus
    /// approved transfer credit, and GPA for the given semester. Standing follows the GPA through the student's own rules.
    /// </summary>
    public static async Task<Student?> RecalculateStudentAsync(ISMSDbContext db, Guid studentId, Guid? semesterId, CancellationToken ct)
    {
        var student = await db.Students.FirstOrDefaultAsync(s => s.Id == studentId, ct);
        if (student == null) return null;

        var posted = await db.GradeRecords.AsNoTracking()
            .Where(g => g.StudentId == studentId && g.ApprovedByRegistrarAtUtc != null && g.Enrollment.Status != EnrollmentStatus.Dropped && g.Enrollment.Status != EnrollmentStatus.Withdrawn)
            .Select(g => new { g.GradePoints, g.CourseSection.Course.Credits, g.CourseSection.SemesterId })
            .ToListAsync(ct);

        decimal Gpa(IEnumerable<(decimal Points, int Credits)> rows)
        {
            var list = rows.ToList();
            int credits = list.Sum(r => r.Credits);
            return credits == 0 ? 0m : Math.Round(list.Sum(r => r.Points * r.Credits) / credits, 2);
        }

        var cumulative = Gpa(posted.Select(p => (p.GradePoints, p.Credits)));
        var current = semesterId == null ? student.CurrentGpa : Gpa(posted.Where(p => p.SemesterId == semesterId).Select(p => (p.GradePoints, p.Credits)));
        int earned = posted.Where(p => p.GradePoints > 0m).Sum(p => p.Credits)
                     + await db.TransferCredits.Where(t => t.StudentId == studentId && t.Status == TransferCreditStatus.Approved).SumAsync(t => (int?)t.CreditsAwarded, ct) ?? 0;

        student.UpdateGpa(current, cumulative, earned);
        return student;
    }
}
