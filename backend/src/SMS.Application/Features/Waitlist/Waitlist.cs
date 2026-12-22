using SMS.Application.Common.Institution;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Notifications;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;

namespace SMS.Application.Features.Waitlist;

public record WaitlistEntryDto(
    Guid Id, Guid CourseSectionId, string CourseCode, string CourseTitle, string SectionNumber,
    string Status, int Position, DateTime JoinedAtUtc, DateTime? OfferExpiresAtUtc);

[RequiresFeature(InstitutionFeature.Waitlist)]
public record GetStudentWaitlistQuery(Guid StudentId) : IRequest<List<WaitlistEntryDto>>;
[RequiresFeature(InstitutionFeature.Waitlist)]
public record JoinWaitlistCommand(Guid StudentId, Guid CourseSectionId) : IRequest<Guid>;
[RequiresFeature(InstitutionFeature.Waitlist)]
public record LeaveWaitlistCommand(Guid StudentId, Guid EntryId) : IRequest<Unit>;
[RequiresFeature(InstitutionFeature.Waitlist)]
public record ProcessWaitlistsCommand : IRequest<int>;

/// <summary>Seat accounting and offer logic shared by registration, drops and the expiry worker.</summary>
public static class WaitlistRules
{
    public static readonly TimeSpan OfferWindow = TimeSpan.FromHours(24);

    /// <summary>Seats held for other students' live offers.</summary>
    public static async Task<int> ReservedSeatsAsync(ISMSDbContext db, Guid sectionId, Guid? exceptStudentId, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        return await db.WaitlistEntries.CountAsync(w =>
            w.CourseSectionId == sectionId && w.Status == WaitlistStatus.Offered && w.OfferExpiresAtUtc > now &&
            (exceptStudentId == null || w.StudentId != exceptStudentId), ct);
    }

    /// <summary>Expires stale offers, then offers any free seats to the longest-waiting students. Caller saves.</summary>
    public static async Task<int> OfferFreeSeatsAsync(ISMSDbContext db, INotifier notifier, Guid sectionId, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var section = await db.CourseSections.Include(s => s.Course).FirstAsync(s => s.Id == sectionId, ct);
        var entries = await db.WaitlistEntries
            .Where(w => w.CourseSectionId == sectionId && (w.Status == WaitlistStatus.Waiting || w.Status == WaitlistStatus.Offered))
            .OrderBy(w => w.JoinedAtUtc).ToListAsync(ct);

        foreach (var stale in entries.Where(w => w.Status == WaitlistStatus.Offered && w.OfferExpiresAtUtc <= now))
        {
            stale.Expire();
            var u = await db.Students.Where(s => s.Id == stale.StudentId).Select(s => s.UserId).FirstAsync(ct);
            notifier.Notify(u, "Waitlist offer expired", $"Your seat offer for {section.Course.Code}-{section.SectionNumber} expired.");
        }

        int live = entries.Count(w => w.HasLiveOffer(now));
        int free = section.MaxCapacity - section.CurrentEnrollment - live;
        int offered = 0;
        foreach (var next in entries.Where(w => w.Status == WaitlistStatus.Waiting))
        {
            if (free <= 0) break;
            next.Offer(now + OfferWindow);
            var userId = await db.Students.Where(s => s.Id == next.StudentId).Select(s => s.UserId).FirstAsync(ct);
            notifier.Notify(userId, "A seat opened up",
                $"A seat is available in {section.Course.Code}-{section.SectionNumber}. Register within 24 hours to claim it.");
            free--;
            offered++;
        }
        return offered;
    }
}

public class WaitlistHandlers :
    IRequestHandler<GetStudentWaitlistQuery, List<WaitlistEntryDto>>,
    IRequestHandler<JoinWaitlistCommand, Guid>,
    IRequestHandler<LeaveWaitlistCommand, Unit>,
    IRequestHandler<ProcessWaitlistsCommand, int>
{
    private readonly ISMSDbContext _db;
    private readonly INotifier _notifier;

    public WaitlistHandlers(ISMSDbContext db, INotifier notifier)
    {
        _db = db;
        _notifier = notifier;
    }

    public async Task<List<WaitlistEntryDto>> Handle(GetStudentWaitlistQuery r, CancellationToken ct)
    {
        var mine = await _db.WaitlistEntries.AsNoTracking()
            .Where(w => w.StudentId == r.StudentId && (w.Status == WaitlistStatus.Waiting || w.Status == WaitlistStatus.Offered))
            .ToListAsync(ct);
        var sectionIds = mine.Select(w => w.CourseSectionId).ToList();
        var sections = await _db.CourseSections.AsNoTracking().Include(s => s.Course)
            .Where(s => sectionIds.Contains(s.Id)).ToDictionaryAsync(s => s.Id, ct);
        var queues = await _db.WaitlistEntries.AsNoTracking()
            .Where(w => sectionIds.Contains(w.CourseSectionId) && (w.Status == WaitlistStatus.Waiting || w.Status == WaitlistStatus.Offered))
            .Select(w => new { w.CourseSectionId, w.StudentId, w.JoinedAtUtc }).ToListAsync(ct);

        return mine.OrderBy(w => w.JoinedAtUtc).Select(w =>
        {
            var s = sections[w.CourseSectionId];
            int pos = queues.Count(q => q.CourseSectionId == w.CourseSectionId && q.JoinedAtUtc <= w.JoinedAtUtc);
            return new WaitlistEntryDto(w.Id, s.Id, s.Course.Code, s.Course.Title, s.SectionNumber,
                w.Status.ToString(), pos, w.JoinedAtUtc, w.OfferExpiresAtUtc);
        }).ToList();
    }

    public async Task<Guid> Handle(JoinWaitlistCommand r, CancellationToken ct)
    {
        var student = await _db.Students.FirstOrDefaultAsync(s => s.Id == r.StudentId, ct)
                      ?? throw new KeyNotFoundException("Student not found.");
        if (!student.CanRegisterCourses)
            throw new InvalidOperationException("You cannot join a waitlist while a hold or restriction blocks registration.");

        var section = await _db.CourseSections.Include(s => s.Course).Include(s => s.Semester)
                          .FirstOrDefaultAsync(s => s.Id == r.CourseSectionId, ct)
                      ?? throw new KeyNotFoundException("Course section not found.");

        var now = DateTime.UtcNow;
        if (now > section.Semester.RegistrationEndDateUtc)
            throw new InvalidOperationException("Registration for this semester has closed.");

        int reserved = await ReservedFor(section.Id, null, ct);
        if (section.CurrentEnrollment + reserved < section.MaxCapacity)
            throw new InvalidOperationException("This section still has open seats. Register for it directly.");

        bool enrolled = await _db.Enrollments.AnyAsync(e => e.StudentId == student.Id && e.Status == EnrollmentStatus.Enrolled &&
                                                           e.CourseSection.CourseId == section.CourseId && e.CourseSection.SemesterId == section.SemesterId, ct);
        if (enrolled) throw new InvalidOperationException($"You are already enrolled in {section.Course.Code} this semester.");

        bool queued = await _db.WaitlistEntries.AnyAsync(w => w.StudentId == student.Id && w.CourseSectionId == section.Id &&
                                                             (w.Status == WaitlistStatus.Waiting || w.Status == WaitlistStatus.Offered), ct);
        if (queued) throw new InvalidOperationException("You are already on this waitlist.");

        var entry = new WaitlistEntry(student.Id, section.Id);
        _db.WaitlistEntries.Add(entry);
        await _db.SaveChangesAsync(ct);
        return entry.Id;
    }

    private Task<int> ReservedFor(Guid sectionId, Guid? except, CancellationToken ct) => WaitlistRules.ReservedSeatsAsync(_db, sectionId, except, ct);

    public async Task<Unit> Handle(LeaveWaitlistCommand r, CancellationToken ct)
    {
        var entry = await _db.WaitlistEntries.FirstOrDefaultAsync(w => w.Id == r.EntryId && w.StudentId == r.StudentId, ct)
                    ?? throw new KeyNotFoundException("Waitlist entry not found.");
        if (entry.Status is not (WaitlistStatus.Waiting or WaitlistStatus.Offered))
            throw new InvalidOperationException("This waitlist entry is no longer active.");
        bool hadOffer = entry.Status == WaitlistStatus.Offered;
        entry.Cancel();
        await _db.SaveChangesAsync(ct);
        if (hadOffer)
        {
            // Pass the freed seat on straight away.
            await WaitlistRules.OfferFreeSeatsAsync(_db, _notifier, entry.CourseSectionId, ct);
            await _db.SaveChangesAsync(ct);
        }
        return Unit.Value;
    }

    /// <summary>Periodic sweep: expire stale offers and hand their seats to the next student.</summary>
    public async Task<int> Handle(ProcessWaitlistsCommand r, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var sectionIds = await _db.WaitlistEntries
            .Where(w => w.Status == WaitlistStatus.Waiting || (w.Status == WaitlistStatus.Offered && w.OfferExpiresAtUtc <= now))
            .Select(w => w.CourseSectionId).Distinct().ToListAsync(ct);
        int total = 0;
        foreach (var id in sectionIds)
            total += await WaitlistRules.OfferFreeSeatsAsync(_db, _notifier, id, ct);
        await _db.SaveChangesAsync(ct);
        return total;
    }
}
