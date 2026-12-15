using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Features.Reports;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Coursework;
using SMS.Domain.Entities.Students;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

public class ReportTests
{
    private static async Task<T> Send<T>(TestHarness h, IRequest<T> request)
    {
        using var s = h.NewScope();
        return await s.ServiceProvider.GetRequiredService<IMediator>().Send(request);
    }

    [Fact]
    public async Task Catalog_ListsEveryReport_AndUnknownKeysAreRejected()
    {
        using var h = new TestHarness();
        Assert.Equal(6, (await Send(h, new ListReportsQuery())).Count);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Send(h, new RunReportQuery("nope", null)));
    }

    [Fact]
    public async Task EnrollmentReport_CountsStudentsEnrollmentsAndCredits()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        using (var s = h.NewScope())
        {
            var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
            db.Enrollments.Add(new Enrollment(sc.StudentId, sc.SectionId, sc.SemesterId));
            db.Enrollments.Add(new Enrollment(sc.StudentId, sc.Section2Id, sc.SemesterId));
            await db.SaveChangesAsync();
        }
        var t = await Send(h, new RunReportQuery("enrollment", sc.SemesterId));
        var row = t.Rows.Single();
        Assert.Equal(new[] { "BSC", "B.Sc. CS", "1", "2", "6" }, row);
    }

    [Fact]
    public async Task GradeReport_OnlyCountsRegistrarApprovedGrades()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        using (var s = h.NewScope())
        {
            var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
            var en = new Enrollment(sc.StudentId, sc.SectionId, sc.SemesterId);
            db.Enrollments.Add(en);
            var g = new GradeRecord(en.Id, sc.StudentId, sc.SectionId);
            g.UpdateScores(40, 50);
            g.SubmitToRegistrar();
            db.GradeRecords.Add(g);
            await db.SaveChangesAsync();
        }
        var before = (await Send(h, new RunReportQuery("grades", sc.SemesterId))).Rows.First(r => r[0] == "CS101");
        Assert.Equal("0", before[3]);

        using (var s = h.NewScope())
        {
            var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
            (await db.GradeRecords.FirstAsync()).ApproveByRegistrar();
            await db.SaveChangesAsync();
        }
        var after = (await Send(h, new RunReportQuery("grades", sc.SemesterId))).Rows.First(r => r[0] == "CS101");
        Assert.Equal("1", after[3]);
        Assert.Equal("1", after[4]); // one A
        Assert.Equal("100%", after[9]);
    }

    [Fact]
    public async Task AttendanceReport_ListsOnlyStudentsBelowTheThreshold_ExcusedAbsencesDontCount()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        using (var s = h.NewScope())
        {
            var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
            var d = new DateOnly(2026, 10, 1);
            // 1 present, 2 absent, 3 excused => 1/3 attended of 3 counted = 33%
            db.AttendanceRecords.Add(new AttendanceRecord(sc.SectionId, sc.StudentId, d, AttendanceStatus.Present, null, sc.UserId));
            db.AttendanceRecords.Add(new AttendanceRecord(sc.SectionId, sc.StudentId, d.AddDays(1), AttendanceStatus.Absent, null, sc.UserId));
            db.AttendanceRecords.Add(new AttendanceRecord(sc.SectionId, sc.StudentId, d.AddDays(2), AttendanceStatus.Absent, null, sc.UserId));
            db.AttendanceRecords.Add(new AttendanceRecord(sc.SectionId, sc.StudentId, d.AddDays(3), AttendanceStatus.Excused, null, sc.UserId));
            await db.SaveChangesAsync();
        }
        var t = await Send(h, new RunReportQuery("attendance", sc.SemesterId));
        var row = t.Rows.Single();
        Assert.Equal("33%", row[5]);
        Assert.Equal("4", row[3]);
    }

    [Fact]
    public void Csv_QuotesCells_AndDefusesSpreadsheetFormulas()
    {
        var t = new ReportTable("k", "T", "d", new() { "Name", "Note" }, new() { new() { "=HYPERLINK(\"evil\")", "plain, with comma" }, new() { "+1", "say \"hi\"" } });
        var csv = Csv.Render(t).Replace("\r\n", "\n").Split('\n');
        Assert.Equal("\"Name\",\"Note\"", csv[0]);
        Assert.StartsWith("\"'=HYPERLINK", csv[1]);
        Assert.Contains("\"plain, with comma\"", csv[1]);
        Assert.StartsWith("\"'+1\"", csv[2]);
        Assert.Contains("\"say \"\"hi\"\"\"", csv[2]);
    }
}
