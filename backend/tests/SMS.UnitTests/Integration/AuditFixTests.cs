using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Features.FinancePortal.Commands;
using SMS.Application.Features.RegistrarPortal.Commands;
using SMS.Application.Features.StudentPortal.Commands;
using SMS.Domain.Entities.Exams;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

/// <summary>Regression tests for the grading pipeline, payments and exam rules found in the end-to-end audit.</summary>
public class AuditFixTests
{
    private static async Task Register(TestHarness h, Scenario sc)
    {
        using var scope = h.NewScope();
        var r = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new RegisterCoursesCommand(sc.StudentId, new List<Guid> { sc.SectionId }));
        Assert.True(r.Success);
    }

    [Fact]
    public async Task Registration_CreatesAGradeRecord_AndPostingCompletesTheEnrollmentAndUpdatesGpa()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await Register(h, sc);

        using (var scope = h.NewScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            var gr = await db.GradeRecords.SingleAsync(g => g.StudentId == sc.StudentId);
            Assert.Null(gr.ApprovedByRegistrarAtUtc);
            gr.UpdateScores(36m, 50m); // A
            gr.SubmitToRegistrar();
            await db.SaveChangesAsync();
        }

        using (var scope = h.NewScope())
        {
            var n = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new PublishSemesterGradesCommand(sc.SemesterId, sc.UserId));
            Assert.Equal(1, n);
        }

        using var verify = h.NewScope();
        var v = verify.ServiceProvider.GetRequiredService<SMSDbContext>();
        var enrollment = await v.Enrollments.SingleAsync(e => e.StudentId == sc.StudentId);
        var student = await v.Students.SingleAsync(s => s.Id == sc.StudentId);
        Assert.Equal(EnrollmentStatus.Completed, enrollment.Status);
        Assert.Equal(3, student.TotalCreditsEarned);
        Assert.True(student.CumulativeGpa > 3.5m);
    }

    [Fact]
    public async Task GradeComponents_AboveTheirCaps_AreRejected()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await Register(h, sc);
        using var scope = h.NewScope();
        var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
        var gr = await db.GradeRecords.SingleAsync();
        Assert.ThrowsAny<Exception>(() => gr.UpdateScores(90m, 60m));
        Assert.ThrowsAny<Exception>(() => gr.UpdateScores(40m, 70m));
    }

    [Fact]
    public async Task CashPayment_IsRecorded_AndAppliedToTheOpenInvoice()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync(perCreditRate: 400m);
        await Register(h, sc);

        using (var scope = h.NewScope())
        {
            // Cash was rejected with "cannot verify a payment that is currently Verified" before the fix.
            await scope.ServiceProvider.GetRequiredService<IMediator>().Send(
                new RecordOverTheCounterPaymentCommand(sc.UserId, sc.StudentId, 500m, "USD", PaymentMethod.Cash, "R-1", "idem-cash-1"));
        }

        using var verify = h.NewScope();
        var invoice = await verify.ServiceProvider.GetRequiredService<SMSDbContext>().StudentInvoices.SingleAsync(i => i.StudentId == sc.StudentId);
        Assert.Equal(500m, invoice.AmountPaid.Amount);
        Assert.Equal(InvoiceStatus.PartiallyPaid, invoice.Status);
    }

    [Fact]
    public async Task AlreadyPassedCourse_CannotBeRegisteredAgain()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await Register(h, sc);
        using (var scope = h.NewScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            var gr = await db.GradeRecords.SingleAsync();
            gr.UpdateScores(30m, 45m);
            gr.SubmitToRegistrar();
            await db.SaveChangesAsync();
            await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new PublishSemesterGradesCommand(sc.SemesterId, sc.UserId));
        }

        using var again = h.NewScope();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => again.ServiceProvider.GetRequiredService<IMediator>()
            .Send(new RegisterCoursesCommand(sc.StudentId, new List<Guid> { sc.SectionId })));
        Assert.Contains("already passed", ex.Message);
    }

    private static async Task<(Guid examId, Guid questionId)> SeedExam(TestHarness h, Guid sectionId, DateTime opens, DateTime closes)
    {
        using var scope = h.NewScope();
        var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
        var exam = new Exam(sectionId, "Quiz", "<p>x</p>", 30, opens, closes, 10m, 5m, randomizeQuestions: false);
        exam.Publish();
        db.Exams.Add(exam);
        var q = new ExamQuestion(exam.Id, 1, "<p>?</p>", QuestionType.MultipleChoice, 10m);
        db.ExamQuestions.Add(q);
        db.ExamQuestionOptions.AddRange(new ExamQuestionOption(q.Id, "a", true, 1), new ExamQuestionOption(q.Id, "b", false, 2));
        await db.SaveChangesAsync();
        return (exam.Id, q.Id);
    }

    [Fact]
    public async Task Exam_CannotBeStartedOutsideItsWindow()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await Register(h, sc);
        var now = DateTime.UtcNow;
        var (future, _) = await SeedExam(h, sc.SectionId, now.AddHours(1), now.AddHours(3));
        var (past, _) = await SeedExam(h, sc.SectionId, now.AddHours(-3), now.AddHours(-1));

        using var scope = h.NewScope();
        var m = scope.ServiceProvider.GetRequiredService<IMediator>();
        await Assert.ThrowsAsync<InvalidOperationException>(() => m.Send(new StartExamSittingCommand(sc.StudentId, future)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => m.Send(new StartExamSittingCommand(sc.StudentId, past)));
    }

    [Fact]
    public async Task ExamAnswer_ForAnotherExamsQuestion_IsRejected_AndSittingCannotOutliveTheWindow()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await Register(h, sc);
        var now = DateTime.UtcNow;
        var (examA, _) = await SeedExam(h, sc.SectionId, now.AddMinutes(-5), now.AddMinutes(10)); // 10 min left of a 30 min exam
        var (_, foreignQuestion) = await SeedExam(h, sc.SectionId, now.AddMinutes(-5), now.AddHours(2));

        using var scope = h.NewScope();
        var m = scope.ServiceProvider.GetRequiredService<IMediator>();
        var sitting = await m.Send(new StartExamSittingCommand(sc.StudentId, examA));
        Assert.True(sitting.ServerDeadlineUtc <= now.AddMinutes(11));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            m.Send(new SubmitExamAnswerCommand(sc.StudentId, sitting.SittingId, foreignQuestion, "x", null)));
    }
}

public class ReRegistrationTests
{
    [Fact]
    public async Task DroppedSection_CanBeRegisteredAgain_AndIsBilledAgain()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync(perCreditRate: 400m);

        async Task<Guid> RegisterAsync()
        {
            using var scope = h.NewScope();
            var r = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new RegisterCoursesCommand(sc.StudentId, new List<Guid> { sc.SectionId }));
            Assert.True(r.Success);
            return await scope.ServiceProvider.GetRequiredService<SMSDbContext>().Enrollments.Select(e => e.Id).SingleAsync();
        }

        var id = await RegisterAsync();
        using (var scope = h.NewScope())
            await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new DropCourseCommand(sc.StudentId, id, "changed my mind"));

        var again = await RegisterAsync(); // used to fail on the unique (student, section) index
        Assert.Equal(id, again);

        using var verify = h.NewScope();
        var db = verify.ServiceProvider.GetRequiredService<SMSDbContext>();
        Assert.Equal(EnrollmentStatus.Enrolled, (await db.Enrollments.SingleAsync()).Status);
        Assert.Single(await db.GradeRecords.ToListAsync());
        var invoice = await db.StudentInvoices.Include(i => i.LineItems).SingleAsync();
        Assert.Equal(1200m, invoice.NetAmountDue.Amount);
    }
}
