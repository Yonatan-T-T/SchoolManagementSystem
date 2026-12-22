using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Institution;
using SMS.Application.Common.Interfaces;
using SMS.Domain.Entities.Institution;
using SMS.Domain.Enums;

namespace SMS.Application.Features.Institution;

/// <summary>What the portals need before anyone signs in: the kind of school and which features to hide.</summary>
public record InstitutionProfileDto(
    InstitutionMode Mode,
    string SchoolName,
    List<InstitutionFeature> DisabledFeatures,
    int PupilSignInFromGrade,
    bool ShowClassRank,
    bool ShowEthiopianCalendar);

/// <summary>The full settings, for the SuperAdmin's school settings page.</summary>
public record InstitutionSettingsDto(
    InstitutionMode Mode,
    string SchoolName,
    int PupilSignInFromGrade,
    decimal PromotionPassMark,
    bool ShowClassRank,
    bool HoldReportCardForUnpaidFees,
    bool ShowEthiopianCalendar,
    bool CanChangeMode,
    List<InstitutionFeature> DisabledFeatures);

public record GetInstitutionProfileQuery : IRequest<InstitutionProfileDto>;
public record GetInstitutionSettingsQuery : IRequest<InstitutionSettingsDto>;

public record UpdateInstitutionSettingsCommand(
    InstitutionMode Mode,
    string? SchoolName,
    int PupilSignInFromGrade,
    decimal PromotionPassMark,
    bool ShowClassRank,
    bool HoldReportCardForUnpaidFees,
    bool ShowEthiopianCalendar) : IRequest<InstitutionSettingsDto>;

public class UpdateInstitutionSettingsValidator : AbstractValidator<UpdateInstitutionSettingsCommand>
{
    public UpdateInstitutionSettingsValidator()
    {
        RuleFor(x => x.Mode).IsInEnum();
        RuleFor(x => x.SchoolName).MaximumLength(InstitutionSettings.MaxSchoolNameLength);
        RuleFor(x => x.PupilSignInFromGrade)
            .InclusiveBetween(InstitutionSettings.LowestGrade, InstitutionSettings.HighestGrade)
            .WithMessage("Choose a grade between KG 1 and Grade 12.");
        RuleFor(x => x.PromotionPassMark).InclusiveBetween(0m, 100m);
    }
}

public class InstitutionHandlers :
    IRequestHandler<GetInstitutionProfileQuery, InstitutionProfileDto>,
    IRequestHandler<GetInstitutionSettingsQuery, InstitutionSettingsDto>,
    IRequestHandler<UpdateInstitutionSettingsCommand, InstitutionSettingsDto>
{
    private readonly ISMSDbContext _db;
    private readonly IInstitutionSettingsProvider _settings;
    private readonly Microsoft.Extensions.Options.IOptions<InstitutionOptions> _options;

    public InstitutionHandlers(ISMSDbContext db, IInstitutionSettingsProvider settings, Microsoft.Extensions.Options.IOptions<InstitutionOptions> options)
    {
        _db = db;
        _settings = settings;
        _options = options;
    }

    public async Task<InstitutionProfileDto> Handle(GetInstitutionProfileQuery request, CancellationToken ct)
    {
        var s = await _settings.GetAsync(ct);
        return new InstitutionProfileDto(s.Mode, s.SchoolName, InstitutionFeatures.DisabledIn(s.Mode).ToList(),
            s.PupilSignInFromGrade, s.ShowClassRank, s.ShowEthiopianCalendar);
    }

    public async Task<InstitutionSettingsDto> Handle(GetInstitutionSettingsQuery request, CancellationToken ct)
    {
        var s = await _settings.GetAsync(ct);
        bool hasStudents = await _db.Students.AnyAsync(ct);
        return ToDto(s, canChangeMode: !hasStudents);
    }

    public async Task<InstitutionSettingsDto> Handle(UpdateInstitutionSettingsCommand request, CancellationToken ct)
    {
        var row = await InstitutionSettingsInitializer.EnsureAsync(_db, _options.Value, ct);
        bool hasStudents = await _db.Students.AnyAsync(ct);

        row.ChangeMode(request.Mode, hasStudents);
        row.UpdatePreferences(request.SchoolName, request.PupilSignInFromGrade, request.PromotionPassMark,
            request.ShowClassRank, request.HoldReportCardForUnpaidFees, request.ShowEthiopianCalendar);
        await _db.SaveChangesAsync(ct);

        _settings.Invalidate();
        return ToDto(InstitutionSettingsSnapshot.From(row), canChangeMode: !hasStudents);
    }

    private static InstitutionSettingsDto ToDto(InstitutionSettingsSnapshot s, bool canChangeMode) => new(
        s.Mode, s.SchoolName, s.PupilSignInFromGrade, s.PromotionPassMark, s.ShowClassRank,
        s.HoldReportCardForUnpaidFees, s.ShowEthiopianCalendar, canChangeMode,
        InstitutionFeatures.DisabledIn(s.Mode).ToList());
}
