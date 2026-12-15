using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Features.Documents;
using SMS.Application.Features.StudentPortal.Queries;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

public class DocumentTests
{
    private static async Task<T> Send<T>(TestHarness h, IRequest<T> request)
    {
        using var s = h.NewScope();
        return await s.ServiceProvider.GetRequiredService<IMediator>().Send(request);
    }

    [Fact]
    public async Task Transcript_CarriesACodeThatVerifies_WithoutRevealingGrades()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var t = await Send(h, new GetOfficialTranscriptQuery(sc.StudentId));

        var v = await Send(h, new VerifyDocumentQuery(t.VerificationCode.ToLower()));
        Assert.True(v.Found);
        Assert.True(v.Valid);
        Assert.Equal("Test Student", v.HolderName);
        Assert.Equal("Transcript", v.Type);
        Assert.Contains("cumulativeGpa", v.Facts!.Keys);
        Assert.DoesNotContain("studentId", v.Facts.Keys);
        Assert.DoesNotContain("studentNumber", v.Facts.Keys);
    }

    [Fact]
    public async Task SameFacts_ReuseTheCode_ChangedFactsGetANewOne()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var a = await Send(h, new GetOfficialTranscriptQuery(sc.StudentId));
        var b = await Send(h, new GetOfficialTranscriptQuery(sc.StudentId));
        Assert.Equal(a.VerificationCode, b.VerificationCode);

        using (var s = h.NewScope())
        {
            var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
            (await db.Students.FirstAsync(x => x.Id == sc.StudentId)).UpdateGpa(3.2m, 3.2m, 12);
            await db.SaveChangesAsync();
        }
        var c = await Send(h, new GetOfficialTranscriptQuery(sc.StudentId));
        Assert.NotEqual(a.VerificationCode, c.VerificationCode);
        Assert.Equal(2, (await Send(h, new ListStudentDocumentsQuery(sc.StudentId))).Count);
    }

    [Fact]
    public async Task UnknownCode_IsNotFound_AndRevokedCodeIsInvalid()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        Assert.False((await Send(h, new VerifyDocumentQuery("TR-DOESNOTEXIST"))).Found);

        var t = await Send(h, new GetOfficialTranscriptQuery(sc.StudentId));
        await Send(h, new RevokeDocumentCommand(t.VerificationCode, "Issued in error"));
        var v = await Send(h, new VerifyDocumentQuery(t.VerificationCode));
        Assert.True(v.Found);
        Assert.False(v.Valid);
        Assert.True(v.Revoked);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send(h, new RevokeDocumentCommand(t.VerificationCode, "again")));
    }

    [Fact]
    public async Task TamperedRecord_FailsTheIntegrityCheck()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var t = await Send(h, new GetOfficialTranscriptQuery(sc.StudentId));

        using (var s = h.NewScope())
        {
            var db = s.ServiceProvider.GetRequiredService<SMSDbContext>();
            await db.Database.ExecuteSqlRawAsync("UPDATE IssuedDocuments SET Payload = REPLACE(Payload, '0.00', '4.00')");
        }
        var v = await Send(h, new VerifyDocumentQuery(t.VerificationCode));
        Assert.True(v.Found);
        Assert.False(v.Valid);
        Assert.Null(v.HolderName);
    }

    [Fact]
    public async Task EnrollmentLetter_IsIssuedAndVerifiable()
    {
        using var h = new TestHarness();
        var sc = await h.SeedScenarioAsync();
        var letter = await Send(h, new GetEnrollmentLetterQuery(sc.StudentId));
        Assert.StartsWith("EL-", letter.VerificationCode);
        var v = await Send(h, new VerifyDocumentQuery(letter.VerificationCode));
        Assert.True(v.Valid);
        Assert.Equal("EnrollmentLetter", v.Type);
    }
}
