using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Interfaces;
using SMS.Domain.Entities.Finance;

namespace SMS.Application.Common.Services;

/// <summary>
/// Single source of truth for which <see cref="FeeStructure"/> applies to a student's program in a semester.
/// Never invents a price: when the finance office has not configured a tariff, billing must fail loudly.
/// </summary>
public static class FeeStructureResolver
{
    public static async Task<FeeStructure> ResolveAsync(
        ISMSDbContext dbContext,
        Guid programId,
        Guid semesterId,
        CancellationToken cancellationToken)
    {
        var academicYearId = await dbContext.Semesters
            .AsNoTracking()
            .Where(s => s.Id == semesterId)
            .Select(s => (Guid?)s.AcademicCalendarYearId)
            .FirstOrDefaultAsync(cancellationToken);

        var candidates = await dbContext.FeeStructures
            .Where(fs => fs.ProgramId == programId)
            .ToListAsync(cancellationToken);

        // Prefer the tariff of the semester's academic year; otherwise the most recently created one.
        var match = candidates.FirstOrDefault(fs => academicYearId.HasValue && fs.AcademicCalendarYearId == academicYearId.Value)
                    ?? candidates.OrderByDescending(fs => fs.CreatedAtUtc).FirstOrDefault();

        return match ?? throw new InvalidOperationException(
            "No fee structure is configured for this program. Ask the finance office to configure tuition rates before registering.");
    }
}
