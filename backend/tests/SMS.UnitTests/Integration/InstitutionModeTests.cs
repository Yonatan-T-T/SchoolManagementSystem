using System.Reflection;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Institution;
using SMS.Application.Features.Institution;
using SMS.Application.Features.StudentPortal.Commands;
using SMS.Application.Features.StudentPortal.Queries;
using SMS.Application.Features.Waitlist;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Institution;
using SMS.Domain.Enums;
using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

/// <summary>K-12 phase A: the school-type setting, the feature gate and grade levels.</summary>
public class InstitutionModeTests
{
    private static async Task SetModeAsync(TestHarness h, InstitutionMode mode)
    {
        using (var scope = h.NewScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
            var row = await db.InstitutionSettings.FirstOrDefaultAsync();
            if (row is null) db.InstitutionSettings.Add(new InstitutionSettings(mode));
            else row.ChangeMode(mode, schoolHasStudents: false);
            await db.SaveChangesAsync();
        }
        h.Services.GetRequiredService<IInstitutionSettingsProvider>().Invalidate();
    }

    // ---------- Grade levels ----------

    [Theory]
    [InlineData(-2, "KG1", "KG 1", SchoolStage.Kindergarten)]
    [InlineData(0, "KG3", "KG 3", SchoolStage.Kindergarten)]
    [InlineData(1, "G01", "Grade 1", SchoolStage.Primary)]
    [InlineData(6, "G06", "Grade 6", SchoolStage.Primary)]
    [InlineData(7, "G07", "Grade 7", SchoolStage.Middle)]
    [InlineData(8, "G08", "Grade 8", SchoolStage.Middle)]
    [InlineData(9, "G09", "Grade 9", SchoolStage.Secondary)]
    [InlineData(12, "G12", "Grade 12", SchoolStage.Secondary)]
    public void GradeLevels_FollowTheEthiopianStructure(int order, string code, string name, SchoolStage stage)
    {
        var grade = Program.CreateGradeLevel(Guid.NewGuid(), order);
        Assert.Equal(code, grade.Code);
        Assert.Equal(name, grade.Name);
        Assert.Equal(stage, grade.Stage);
        Assert.Equal(order, grade.GradeOrder);
        Assert.True(grade.IsGradeLevel);
    }

    [Theory]
    [InlineData(-3)]
    [InlineData(13)]
    public void GradeLevels_OutsideKg1ToGrade12_AreRejected(int order) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Program.CreateGradeLevel(Guid.NewGuid(), order));

    [Fact]
    public void UniversityPrograms_AreDegreesByDefault()
    {
        var program = new Program(Guid.NewGuid(), "BSC", "B.Sc.", DegreeType.Bachelor, 120);
        Assert.Equal(ProgramKind.Degree, program.Kind);
        Assert.Null(program.GradeOrder);
        Assert.False(program.IsGradeLevel);
    }

    [Fact]
    public async Task OnlyOneProgramPerGrade_CanBeStored()
    {
        using var h = new TestHarness();
        using var scope = h.NewScope();
        var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
        var dept = new Department("GEN", "General");
        db.Departments.Add(dept);
        var degree1 = new Program(dept.Id, "BSC", "B.Sc.", DegreeType.Bachelor, 120);
        var degree2 = new Program(dept.Id, "MSC", "M.Sc.", DegreeType.Master, 60);
        db.Programs.AddRange(degree1, degree2, Program.CreateGradeLevel(dept.Id, 7));
        await db.SaveChangesAsync(); // many degree programs (no grade) are fine

        var duplicate = Program.CreateGradeLevel(dept.Id, 7);
        typeof(Program).GetProperty(nameof(Program.Code))!.SetValue(duplicate, "G07B"); // a different code, same grade
        db.Programs.Add(duplicate);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    // ---------- Settings entity ----------

    [Fact]
    public void Mode_CannotChangeOnceStudentsExist()
    {
        var settings = new InstitutionSettings(InstitutionMode.University);
        var ex = Assert.Throws<InvalidOperationException>(() => settings.ChangeMode(InstitutionMode.K12, schoolHasStudents: true));
        Assert.Contains("cannot be changed", ex.Message);
        Assert.Equal(InstitutionMode.University, settings.Mode);

        settings.ChangeMode(InstitutionMode.University, schoolHasStudents: true); // unchanged mode is always fine
        settings.ChangeMode(InstitutionMode.K12, schoolHasStudents: false);
        Assert.Equal(InstitutionMode.K12, settings.Mode);
    }

    [Fact]
    public void Preferences_AreValidated_AndDefaultsMatchTheDesign()
    {
        var settings = new InstitutionSettings(InstitutionMode.K12);
        Assert.Equal(7, settings.PupilSignInFromGrade);
        Assert.Equal(50m, settings.PromotionPassMark);
        Assert.True(settings.ShowClassRank);
        Assert.False(settings.HoldReportCardForUnpaidFees);
        Assert.True(settings.ShowEthiopianCalendar);
        Assert.Equal(InstitutionSettings.SingletonId, settings.Id);

        Assert.Throws<ArgumentOutOfRangeException>(() => settings.UpdatePreferences(null, 13, 50m, true, false, true));
        Assert.Throws<ArgumentOutOfRangeException>(() => settings.UpdatePreferences(null, 7, 101m, true, false, true));
        Assert.Throws<ArgumentException>(() => settings.UpdatePreferences(new string('x', 151), 7, 50m, true, false, true));
        Assert.Throws<ArgumentOutOfRangeException>(() => new InstitutionSettings((InstitutionMode)99));
    }

    // ---------- Feature catalogue ----------

    [Fact]
    public void EachSchoolType_HidesOnlyTheOtherTypesFeatures()
    {
        // A university has everything except the K-12 classes, report cards and monthly fees.
        var k12Only = new[] { InstitutionFeature.Classes, InstitutionFeature.ReportCards, InstitutionFeature.MonthlyBilling, InstitutionFeature.SchoolSignIn };
        Assert.Equal(k12Only, InstitutionFeatures.DisabledIn(InstitutionMode.University));
        var hidden = InstitutionFeatures.DisabledIn(InstitutionMode.K12);
        Assert.Equal(Enum.GetValues<InstitutionFeature>().Length - k12Only.Length, hidden.Count); // every other feature is university-only
        Assert.All(k12Only, f => Assert.DoesNotContain(f, hidden));
        Assert.Contains(InstitutionFeature.LetterGrades, hidden);
        Assert.Contains(InstitutionFeature.CourseRegistration, hidden);
        Assert.Contains(InstitutionFeature.DegreeAudit, hidden);
        Assert.Contains(InstitutionFeature.PerCreditBilling, hidden);
    }

    /// <summary>Guards the gate itself: a request that loses its attribute would reach the other kind of school.</summary>
    [Fact]
    public void ExactlyTheSchoolTypeSpecificRequests_AreGated()
    {
        var expected = new[]
        {
            "RegisterCoursesCommand", "DropCourseCommand", "GetAvailableCourseSectionsQuery",
            "GetStudentWaitlistQuery", "JoinWaitlistCommand", "LeaveWaitlistCommand", "ProcessWaitlistsCommand",
            "ApproveCourseOverloadCommand", "ConfigureCoursePrerequisiteCommand",
            "GetDegreeAuditQuery", "ApplyForGraduationCommand", "WithdrawGraduationApplicationCommand", "ListGraduationApplicationsQuery",
            "ReviewGraduationApplicationCommand", "GetProgramRequirementsQuery", "SetProgramRequirementsCommand",
            "SubmitTransferCreditCommand", "GetStudentTransferCreditsQuery", "ListTransferCreditsQuery", "ReviewTransferCreditCommand",
            "AssignAdvisorCommand", "AssignAdvisorToProgramCommand", "GetAdviseesQuery", "GetAdviseeDetailQuery", "AddAdvisingNoteCommand",
            "GetStudentAdvisingQuery", "ListAdvisorsQuery",
            "GetPendingEvaluationsQuery", "SubmitEvaluationCommand", "GetInstructorEvaluationsQuery", "GetEvaluationSummaryQuery",
            "GetOfficialTranscriptQuery", "SetAcademicStandingCommand",
            "ConfigureFeeStructureCommand", "GenerateSemesterInvoicesCommand",
            // K-12 only (phase B): refused in a university.
            "GetSchoolYearsQuery", "SetUpSchoolYearCommand", "SetCurrentSemesterCommand", "SetUpGradesCommand", "GetGradeLevelsQuery",
            "AddGradeSubjectCommand", "UpdateGradeSubjectCommand", "RemoveGradeSubjectCommand",
            "GetClassGroupsQuery", "GetClassGroupQuery", "CreateClassGroupCommand", "UpdateClassGroupCommand", "DeleteClassGroupCommand",
            "UpdateSubjectClassCommand", "GetUnplacedPupilsQuery", "PlacePupilsCommand", "RemovePupilFromClassCommand", "GetTeacherLookupQuery",
            "GetHomeroomClassesQuery", "GetDailyRegisterQuery", "SaveDailyRegisterCommand", "GetPupilClassQuery",
            // K-12 only (phase C): marks, semester results, report cards and promotion.
            "GetMarksheetQuery", "SetAssessmentsCommand", "SaveMarksCommand", "SubmitMarksCommand", "RequestMarkChangeCommand",
            "GetResultSemestersQuery", "GetClassResultsQuery", "SaveConductCommand", "SubmitClassResultsCommand", "ReturnClassResultsCommand", "ApproveClassResultsCommand",
            "GetPendingResultSheetsQuery", "ListReportCardsQuery", "GetReportCardQuery",
            "GetPromotionListQuery", "SavePromotionDecisionsCommand", "SubmitPromotionCommand", "ReturnPromotionCommand", "ApprovePromotionCommand",
            // University only (phase C): 40/60 grade entry and the registrar publishing a semester's grades.
            "UpdateStudentGradeCommand", "SubmitSectionGradesCommand", "RequestGradeChangeCommand", "PublishSemesterGradesCommand",
            // K-12 only (phase D): monthly fees per grade, the month's bills and late fees.
            "GetMonthlyFeesQuery", "SetMonthlyFeeCommand", "GenerateMonthlyBillsCommand", "GetMonthBillsQuery", "ApplyLateFeesCommand",
            "GetClassAccountsQuery", "AddGuardianCommand", "IssueSignInSlipsCommand", "RemoveGuardianCommand",
        };

        var gated = typeof(InstitutionFeatures).Assembly.GetTypes()
            .Where(t => t.GetCustomAttribute<RequiresFeatureAttribute>() is not null)
            .Select(t => t.Name)
            .OrderBy(n => n)
            .ToList();

        Assert.Equal(expected.OrderBy(n => n).ToList(), gated);
        Assert.All(typeof(InstitutionFeatures).Assembly.GetTypes().Where(t => t.GetCustomAttribute<RequiresFeatureAttribute>() is not null),
            t => Assert.True(t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>)) || typeof(IRequest).IsAssignableFrom(t),
                $"{t.Name} carries the feature attribute but is not a MediatR request, so the gate would never see it."));
    }

    [Fact]
    public void FeatureUnavailable_IsShownAs404NotAvailable()
    {
        var (status, title, detail) = ExceptionPolicy.Classify(new FeatureUnavailableException(InstitutionFeature.Waitlist), includeDetail: false);
        Assert.Equal(404, status);
        Assert.Equal("Not Available", title);
        Assert.Contains("not available", detail);
    }

    // ---------- The gate in the real pipeline ----------

    [Fact]
    public async Task K12School_RefusesUniversityOnlyRequests_BeforeValidation()
    {
        using var h = new TestHarness();
        var s = await h.SeedScenarioAsync();
        await SetModeAsync(h, InstitutionMode.K12);

        using var scope = h.NewScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        var ex = await Assert.ThrowsAsync<FeatureUnavailableException>(() =>
            mediator.Send(new RegisterCoursesCommand(s.StudentId, new List<Guid> { s.SectionId })));
        Assert.Equal(InstitutionFeature.CourseRegistration, ex.Feature);

        // An invalid request is still refused as "not available", not as a validation error.
        await Assert.ThrowsAsync<FeatureUnavailableException>(() => mediator.Send(new RegisterCoursesCommand(Guid.Empty, new List<Guid>())));
        await Assert.ThrowsAsync<FeatureUnavailableException>(() => mediator.Send(new GetStudentWaitlistQuery(s.StudentId)));
        await Assert.ThrowsAsync<FeatureUnavailableException>(() => mediator.Send(new GetOfficialTranscriptQuery(s.StudentId)));

        // Nothing was written by the refused registration.
        var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();
        Assert.False(await db.Enrollments.AnyAsync(e => e.StudentId == s.StudentId));

        // Shared features keep working.
        var grades = await mediator.Send(new GetStudentGradesQuery(s.StudentId));
        Assert.NotNull(grades);
    }

    [Fact]
    public async Task UniversitySchool_StillRegistersCourses()
    {
        using var h = new TestHarness();
        var s = await h.SeedScenarioAsync();
        await SetModeAsync(h, InstitutionMode.University);

        using var scope = h.NewScope();
        var result = await scope.ServiceProvider.GetRequiredService<IMediator>()
            .Send(new RegisterCoursesCommand(s.StudentId, new List<Guid> { s.SectionId }));
        Assert.NotNull(result);
        Assert.True(await scope.ServiceProvider.GetRequiredService<SMSDbContext>().Enrollments.AnyAsync(e => e.StudentId == s.StudentId));
    }

    // ---------- Settings provider and first start ----------

    [Fact]
    public async Task WithNoStoredSettings_TheConfiguredModeIsUsed_AndNothingIsWritten()
    {
        using var h = new TestHarness(services => services.Configure<InstitutionOptions>(o => o.Mode = InstitutionMode.K12));
        var settings = await h.Services.GetRequiredService<IInstitutionSettingsProvider>().GetAsync();
        Assert.Equal(InstitutionMode.K12, settings.Mode);
        Assert.False(settings.IsStored);

        using var scope = h.NewScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<SMSDbContext>().InstitutionSettings.AnyAsync());
    }

    [Fact]
    public async Task OnceStored_ChangingTheConfigurationDoesNotSwitchTheSchoolType()
    {
        using var h = new TestHarness(services => services.Configure<InstitutionOptions>(o => o.Mode = InstitutionMode.University));
        await SetModeAsync(h, InstitutionMode.K12); // stored as K-12, configuration still says University

        var settings = await h.Services.GetRequiredService<IInstitutionSettingsProvider>().GetAsync();
        Assert.Equal(InstitutionMode.K12, settings.Mode);
        Assert.True(settings.IsStored);
    }

    [Fact]
    public async Task Initializer_CreatesTheRowOnce_FromConfiguration()
    {
        using var h = new TestHarness();
        using var scope = h.NewScope();
        var db = scope.ServiceProvider.GetRequiredService<SMSDbContext>();

        var first = await InstitutionSettingsInitializer.EnsureAsync(db, new InstitutionOptions { Mode = InstitutionMode.K12, SchoolName = "Demo School" });
        var second = await InstitutionSettingsInitializer.EnsureAsync(db, new InstitutionOptions { Mode = InstitutionMode.University });

        Assert.Equal(InstitutionMode.K12, second.Mode);
        Assert.Equal("Demo School", second.SchoolName);
        Assert.Same(first, second);
        Assert.Equal(1, await db.InstitutionSettings.CountAsync());
    }

    // ---------- Settings endpoint handlers ----------

    [Fact]
    public async Task SuperAdmin_CanSwitchToK12_BeforeAnyStudentExists_AndThePortalsSeeItAtOnce()
    {
        using var h = new TestHarness();
        using var scope = h.NewScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        var before = await mediator.Send(new GetInstitutionProfileQuery());
        Assert.Equal(InstitutionMode.University, before.Mode);
        Assert.Equal(new[] { InstitutionFeature.Classes, InstitutionFeature.ReportCards, InstitutionFeature.MonthlyBilling, InstitutionFeature.SchoolSignIn }, before.DisabledFeatures);
        Assert.True((await mediator.Send(new GetInstitutionSettingsQuery())).CanChangeMode);

        var saved = await mediator.Send(new UpdateInstitutionSettingsCommand(InstitutionMode.K12, "  Addis Demo School ", 5, 55m, false, true, true));
        Assert.Equal(InstitutionMode.K12, saved.Mode);
        Assert.Equal("Addis Demo School", saved.SchoolName);
        Assert.Equal(5, saved.PupilSignInFromGrade);

        var after = await mediator.Send(new GetInstitutionProfileQuery()); // cache was refreshed
        Assert.Equal(InstitutionMode.K12, after.Mode);
        Assert.Contains(InstitutionFeature.CourseRegistration, after.DisabledFeatures);
        Assert.False(after.ShowClassRank);
    }

    [Fact]
    public async Task SchoolType_IsLocked_OnceStudentsExist_ButOtherSettingsCanChange()
    {
        using var h = new TestHarness();
        await h.SeedScenarioAsync();
        using var scope = h.NewScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

        Assert.False((await mediator.Send(new GetInstitutionSettingsQuery())).CanChangeMode);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            mediator.Send(new UpdateInstitutionSettingsCommand(InstitutionMode.K12, null, 7, 50m, true, false, true)));
        Assert.Contains("cannot be changed", ex.Message);
        Assert.Equal(InstitutionMode.University, (await mediator.Send(new GetInstitutionProfileQuery())).Mode);

        var saved = await mediator.Send(new UpdateInstitutionSettingsCommand(InstitutionMode.University, "Campus", 7, 50m, true, false, false));
        Assert.Equal("Campus", saved.SchoolName);
        Assert.False(saved.ShowEthiopianCalendar);
    }

    [Fact]
    public async Task InvalidSettings_AreRejectedByValidation()
    {
        using var h = new TestHarness();
        using var scope = h.NewScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        await Assert.ThrowsAsync<ValidationException>(() =>
            mediator.Send(new UpdateInstitutionSettingsCommand(InstitutionMode.K12, null, 20, 50m, true, false, true)));
        await Assert.ThrowsAsync<ValidationException>(() =>
            mediator.Send(new UpdateInstitutionSettingsCommand((InstitutionMode)7, null, 7, 50m, true, false, true)));
    }
}
