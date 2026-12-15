using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Features.Auth.Commands;
using SMS.Application.Features.StudentPortal.Commands;
using SMS.Domain.Entities.Exams;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

public class ExamAndMfaTests
{
    [Fact]
    public async Task ResumedExam_ReturnsTheOptionTheStudentAlreadyChose()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();

        using (var scope = h.NewScope())
        {
            var reg = await scope.ServiceProvider.GetRequiredService<IMediator>()
                .Send(new RegisterCoursesCommand(sc.StudentId, new List<Guid> { sc.SectionId }));
            Assert.True(reg.Success);
        }

        Guid examId, optionId;
        using (var scope = h.NewScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            var now = DateTime.UtcNow;
            var exam = new Exam(sc.SectionId, "Midterm", "<p>x</p>", 30, now.AddMinutes(-5), now.AddHours(2), 10m, 5m, randomizeQuestions: false);
            exam.Publish();
            db.Exams.Add(exam);
            var q = new ExamQuestion(exam.Id, 1, "<p>2+2?</p>", QuestionType.MultipleChoice, 10m);
            db.ExamQuestions.Add(q);
            var right = new ExamQuestionOption(q.Id, "4", true, 1);
            var wrong = new ExamQuestionOption(q.Id, "5", false, 2);
            db.ExamQuestionOptions.AddRange(right, wrong);
            await db.SaveChangesAsync();
            examId = exam.Id;
            optionId = wrong.Id;
        }

        Guid sittingId, questionId;
        using (var scope = h.NewScope())
        {
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            var sitting = await mediator.Send(new StartExamSittingCommand(sc.StudentId, examId));
            sittingId = sitting.SittingId;
            questionId = sitting.Questions.Single().QuestionId;
            Assert.Null(sitting.Questions.Single().CurrentStudentResponse);
            await mediator.Send(new SubmitExamAnswerCommand(sc.StudentId, sittingId, questionId, null, optionId));
        }

        using var again = h.NewScope();
        var resumed = await again.ServiceProvider.GetRequiredService<IMediator>().Send(new StartExamSittingCommand(sc.StudentId, examId));

        Assert.Equal(sittingId, resumed.SittingId);
        Assert.Equal(optionId.ToString(), resumed.Questions.Single().CurrentStudentResponse);
    }

    [Fact]
    public async Task PrivilegedUser_IsToldToEnrollMfa_UntilEnrolled_AndTheFlagClearsOnRefresh()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();

        // Promote the seeded user to a privileged role.
        using (var scope = h.NewScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            var role = new SMS.Domain.Entities.Security.Role(UserRoleType.Registrar, "Registrar");
            db.Roles.Add(role);
            db.UserRoles.Add(new SMS.Domain.Entities.Security.UserRole(sc.UserId, role.Id));
            await db.SaveChangesAsync();
        }

        string refresh;
        using (var scope = h.NewScope())
        {
            var login = await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new LoginCommand("student@test.edu", "Student@1234!"));
            Assert.True(login.User!.MfaEnrollmentRequired);
            refresh = login.RawRefreshToken!;
        }

        using (var scope = h.NewScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            var totp = scope.ServiceProvider.GetRequiredService<SMS.Application.Common.Interfaces.ITotpService>();
            (await db.Users.FirstAsync(u => u.Id == sc.UserId)).EnableMfa(totp.GenerateSecret());
            await db.SaveChangesAsync();
        }

        using var after = h.NewScope();
        var refreshed = await after.ServiceProvider.GetRequiredService<IMediator>().Send(new RefreshTokenCommand(refresh));
        Assert.False(refreshed.User!.MfaEnrollmentRequired);
        Assert.True(refreshed.User.IsMfaEnabled);
    }
}
