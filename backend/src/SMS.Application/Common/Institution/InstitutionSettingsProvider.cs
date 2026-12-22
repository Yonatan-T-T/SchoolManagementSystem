using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SMS.Application.Common.Interfaces;
using SMS.Domain.Entities.Institution;
using SMS.Domain.Enums;

namespace SMS.Application.Common.Institution;

/// <summary>
/// Configuration section <c>Institution</c>. Only used the first time the system starts: after that the settings
/// row in the database is the source of truth, and changing the environment variable does not switch the mode.
/// </summary>
public class InstitutionOptions
{
    public const string SectionName = "Institution";
    public InstitutionMode Mode { get; set; } = InstitutionMode.University;
    public string? SchoolName { get; set; }
}

public sealed record InstitutionSettingsSnapshot(
    InstitutionMode Mode,
    string SchoolName,
    int PupilSignInFromGrade,
    decimal PromotionPassMark,
    bool ShowClassRank,
    bool HoldReportCardForUnpaidFees,
    bool ShowEthiopianCalendar,
    bool IsStored)
{
    public bool IsEnabled(InstitutionFeature feature) => InstitutionFeatures.IsEnabled(Mode, feature);

    public static InstitutionSettingsSnapshot From(InstitutionSettings s) => new(
        s.Mode, s.SchoolName, s.PupilSignInFromGrade, s.PromotionPassMark, s.ShowClassRank,
        s.HoldReportCardForUnpaidFees, s.ShowEthiopianCalendar, IsStored: true);
}

public interface IInstitutionSettingsProvider
{
    /// <summary>The school's settings. Cached; reading never writes to the database.</summary>
    Task<InstitutionSettingsSnapshot> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>Drop the cached copy after the settings row changes.</summary>
    void Invalidate();
}

/// <summary>One API instance per campus, so an in-memory copy refreshed on every change is enough.</summary>
public sealed class InstitutionSettingsProvider : IInstitutionSettingsProvider
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly InstitutionOptions _options;
    private readonly ILogger<InstitutionSettingsProvider> _logger;
    private volatile InstitutionSettingsSnapshot? _cached;

    public InstitutionSettingsProvider(
        IServiceScopeFactory scopeFactory,
        IOptions<InstitutionOptions> options,
        ILogger<InstitutionSettingsProvider> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<InstitutionSettingsSnapshot> GetAsync(CancellationToken cancellationToken = default)
    {
        var cached = _cached;
        if (cached is not null) return cached;

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ISMSDbContext>();
        var row = await db.InstitutionSettings.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == InstitutionSettings.SingletonId, cancellationToken);

        InstitutionSettingsSnapshot snapshot;
        if (row is null)
        {
            // Not stored yet (first start, or tests): use the configured mode without writing anything.
            snapshot = InstitutionSettingsSnapshot.From(new InstitutionSettings(_options.Mode, _options.SchoolName)) with { IsStored = false };
        }
        else
        {
            snapshot = InstitutionSettingsSnapshot.From(row);
            if (row.Mode != _options.Mode)
            {
                _logger.LogWarning(
                    "Institution:Mode is configured as {Configured} but this school is set up as {Stored}. The stored setting is used; " +
                    "the school type cannot be changed by configuration once it is set.", _options.Mode, row.Mode);
            }
        }

        _cached = snapshot;
        return snapshot;
    }

    public void Invalidate() => _cached = null;
}

/// <summary>Creates the settings row on first start, from configuration, so the school type is fixed from then on.</summary>
public static class InstitutionSettingsInitializer
{
    public static async Task<InstitutionSettings> EnsureAsync(ISMSDbContext db, InstitutionOptions options, CancellationToken cancellationToken = default)
    {
        var row = await db.InstitutionSettings.FirstOrDefaultAsync(s => s.Id == InstitutionSettings.SingletonId, cancellationToken);
        if (row is not null) return row;

        row = new InstitutionSettings(options.Mode, options.SchoolName);
        db.InstitutionSettings.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return row;
    }
}
