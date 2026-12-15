using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Features.Admissions;
using SMS.Domain.Entities.Students;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

public class AdmissionsTests
{
    private static async Task<T> Send<T>(TestHarness h, IRequest<T> request)
    {
        using var s = h.NewScope();
        return await s.ServiceProvider.GetRequiredService<IMediator>().Send(request);
    }

    private static SubmitApplicationCommand Apply(Scenario sc, string email = "new.applicant@test.edu", decimal? gpa = 3.4m) =>
        new("Nia", "Applicant", email, null, new DateOnly(2008, 5, 1), sc.ProgramId, "Central High", gpa, "I love CS");

    [Fact]
    public async Task Submit_Check_Accept_Enroll_CreatesTheStudent()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();

        var receipt = await Send(h, Apply(sc));
        Assert.StartsWith("APP-", receipt.ReferenceNumber);

        var status = await Send(h, new CheckApplicationStatusQuery(receipt.ReferenceNumber.ToLower(), "NEW.applicant@test.edu"));
        Assert.Equal("Submitted", status.Status);

        var app = (await Send(h, new ListApplicationsQuery("Submitted"))).Items.Single();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, new EnrollApplicantCommand(app.Id, new DateOnly(2026, 9, 1), null)));

        await Send(h, new DecideApplicationCommand(app.Id, Guid.NewGuid(), "Accepted", "Welcome"));
        var studentId = await Send(h, new EnrollApplicantCommand(app.Id, DateOnly.FromDateTime(DateTime.UtcNow), sc.SemesterId));

        using var s = h.NewScope();
        var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
        Assert.NotNull(await db.Students.FirstOrDefaultAsync(x => x.Id == studentId));
        var saved = await db.AdmissionApplications.SingleAsync();
        Assert.Equal(AdmissionStatus.Enrolled, saved.Status);
        Assert.Equal(studentId, saved.StudentId);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, new EnrollApplicantCommand(app.Id, DateOnly.FromDateTime(DateTime.UtcNow), null)));
    }

    [Fact]
    public async Task StatusLookup_NeedsTheMatchingEmail()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var receipt = await Send(h, Apply(sc));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Send(h, new CheckApplicationStatusQuery(receipt.ReferenceNumber, "someone.else@test.edu")));
    }

    [Fact]
    public async Task DuplicateOpenApplication_OrExistingAccount_IsRefused()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await Send(h, Apply(sc));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, Apply(sc)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, Apply(sc, "student@test.edu")));
    }

    [Fact]
    public async Task Rejection_NeedsAReason_AndAllowsReapplyLater()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await Send(h, Apply(sc));
        var app = (await Send(h, new ListApplicationsQuery(null))).Items.Single();

        await Assert.ThrowsAnyAsync<Exception>(() => Send(h, new DecideApplicationCommand(app.Id, Guid.NewGuid(), "Rejected", null)));
        await Send(h, new DecideApplicationCommand(app.Id, Guid.NewGuid(), "Rejected", "Incomplete transcript"));
        await Send(h, Apply(sc)); // a rejected applicant may apply again
        Assert.Equal(2, (await Send(h, new ListApplicationsQuery(null))).Items.Count);
    }

    [Fact]
    public async Task Validation_RejectsBadGpaAndTooYoungApplicants()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        await Assert.ThrowsAnyAsync<Exception>(() => Send(h, Apply(sc, gpa: 5m)));
        await Assert.ThrowsAnyAsync<Exception>(() => Send(h, Apply(sc) with { DateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow) }));
    }
}
