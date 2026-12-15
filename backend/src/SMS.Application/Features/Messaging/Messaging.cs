using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Exceptions;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Notifications;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;

namespace SMS.Application.Features.Messaging;

public record ThreadSummaryDto(Guid ThreadId, string Subject, Guid PeerUserId, string PeerName, string LastMessagePreview, DateTime LastMessageAtUtc, int Unread);
public record MessageDto(Guid Id, Guid SenderUserId, string SenderName, string Body, DateTime SentAtUtc, bool Mine);
public record ThreadDto(Guid ThreadId, string Subject, Guid PeerUserId, string PeerName, List<MessageDto> Messages);
public record ContactDto(Guid UserId, string Name, string Label);

public record ListThreadsQuery(Guid UserId) : IRequest<List<ThreadSummaryDto>>;
public record GetThreadQuery(Guid UserId, Guid ThreadId) : IRequest<ThreadDto>;
public record SearchContactsQuery(Guid UserId, string? Search) : IRequest<List<ContactDto>>;
public record GetUnreadCountQuery(Guid UserId) : IRequest<int>;
public record StartThreadCommand(Guid SenderUserId, Guid RecipientUserId, string Subject, string Body) : IRequest<Guid>;
public record ReplyCommand(Guid SenderUserId, Guid ThreadId, string Body) : IRequest<Unit>;

public class StartThreadValidator : AbstractValidator<StartThreadCommand>
{
    public StartThreadValidator()
    {
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(4000);
    }
}

public class ReplyValidator : AbstractValidator<ReplyCommand>
{
    public ReplyValidator() => RuleFor(x => x.Body).NotEmpty().MaximumLength(4000);
}

public class MessagingHandlers :
    IRequestHandler<ListThreadsQuery, List<ThreadSummaryDto>>,
    IRequestHandler<GetThreadQuery, ThreadDto>,
    IRequestHandler<SearchContactsQuery, List<ContactDto>>,
    IRequestHandler<GetUnreadCountQuery, int>,
    IRequestHandler<StartThreadCommand, Guid>,
    IRequestHandler<ReplyCommand, Unit>
{
    public const int MaxMessagesPerHour = 30;
    private static readonly UserRoleType[] OfficeRoles =
    {
        UserRoleType.Registrar, UserRoleType.Secretary, UserRoleType.Cashier, UserRoleType.FinanceOfficer,
        UserRoleType.FinanceDirector, UserRoleType.SuperAdmin
    };
    private static readonly EnrollmentStatus[] Relevant = { EnrollmentStatus.Enrolled, EnrollmentStatus.Completed };

    private readonly ISMSDbContext _db;
    private readonly INotifier _notifier;

    public MessagingHandlers(ISMSDbContext db, INotifier notifier)
    {
        _db = db;
        _notifier = notifier;
    }

    // ---- who may message whom --------------------------------------------------------------

    private sealed record Me(Guid UserId, Guid? StudentId, bool IsFaculty, bool IsOffice);

    private async Task<Me> Who(Guid userId, CancellationToken ct)
    {
        var roles = await _db.UserRoles.AsNoTracking().Where(r => r.UserId == userId).Select(r => r.Role.RoleType).ToListAsync(ct);
        if (roles.Contains(UserRoleType.Guardian) && roles.Count == 1)
            throw new ForbiddenAccessException("Guardians cannot send messages.");
        var studentId = await _db.Students.AsNoTracking().Where(s => s.UserId == userId).Select(s => (Guid?)s.Id).FirstOrDefaultAsync(ct);
        bool faculty = await _db.FacultyProfiles.AsNoTracking().AnyAsync(f => f.UserId == userId, ct);
        return new Me(userId, studentId, faculty, roles.Any(r => OfficeRoles.Contains(r)));
    }

    private async Task<bool> CanStart(Me me, Guid recipientUserId, CancellationToken ct)
    {
        if (recipientUserId == me.UserId) return false;
        var recipient = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == recipientUserId && u.IsActive, ct);
        if (recipient == null) return false;
        var recipientRoles = await _db.UserRoles.AsNoTracking().Where(r => r.UserId == recipientUserId).Select(r => r.Role.RoleType).ToListAsync(ct);
        if (recipientRoles.Contains(UserRoleType.Guardian)) return false;

        bool recipientIsStudent = await _db.Students.AsNoTracking().AnyAsync(s => s.UserId == recipientUserId, ct);
        bool recipientIsFaculty = await _db.FacultyProfiles.AsNoTracking().AnyAsync(f => f.UserId == recipientUserId, ct);
        bool recipientIsOffice = recipientRoles.Any(r => OfficeRoles.Contains(r));

        if (me.IsOffice && (recipientIsStudent || recipientIsFaculty)) return true;

        if (me.IsFaculty)
        {
            if (recipientIsOffice) return true;
            if (recipientIsStudent)
            {
                var sid = await _db.Students.AsNoTracking().Where(s => s.UserId == recipientUserId).Select(s => s.Id).FirstAsync(ct);
                bool advisee = await _db.Students.AsNoTracking().AnyAsync(s => s.Id == sid && s.AdvisorUserId == me.UserId, ct);
                bool taught = await _db.Enrollments.AsNoTracking().AnyAsync(e => e.StudentId == sid && Relevant.Contains(e.Status) && e.CourseSection.InstructorId == me.UserId, ct);
                if (advisee || taught) return true;
            }
        }

        if (me.StudentId is Guid mine)
        {
            bool advisor = await _db.Students.AsNoTracking().AnyAsync(s => s.Id == mine && s.AdvisorUserId == recipientUserId, ct);
            bool instructor = await _db.Enrollments.AsNoTracking().AnyAsync(e => e.StudentId == mine && Relevant.Contains(e.Status) && e.CourseSection.InstructorId == recipientUserId, ct);
            if (advisor || instructor) return true;
        }
        return false;
    }

    // ---- commands --------------------------------------------------------------------------

    private async Task EnforceRate(Guid userId, CancellationToken ct)
    {
        var since = DateTime.UtcNow.AddHours(-1);
        if (await _db.Messages.CountAsync(m => m.SenderUserId == userId && m.CreatedAtUtc >= since, ct) >= MaxMessagesPerHour)
            throw new InvalidOperationException($"You can send at most {MaxMessagesPerHour} messages per hour.");
    }

    private async Task<string> NameOf(Guid userId, CancellationToken ct) =>
        (await _db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.FirstName + " " + u.LastName).FirstOrDefaultAsync(ct)) ?? "Someone";

    public async Task<Guid> Handle(StartThreadCommand r, CancellationToken ct)
    {
        var me = await Who(r.SenderUserId, ct);
        if (!await CanStart(me, r.RecipientUserId, ct))
            throw new ForbiddenAccessException("You cannot start a conversation with this person.");
        await EnforceRate(me.UserId, ct);

        var thread = new MessageThread(r.Subject, me.UserId, r.RecipientUserId);
        _db.MessageThreads.Add(thread);
        _db.Messages.Add(new Message(thread.Id, me.UserId, r.Body));
        _notifier.Notify(r.RecipientUserId, "New message", $"{await NameOf(me.UserId, ct)}: {thread.Subject}");
        await _db.SaveChangesAsync(ct);
        return thread.Id;
    }

    public async Task<Unit> Handle(ReplyCommand r, CancellationToken ct)
    {
        var thread = await _db.MessageThreads.FirstOrDefaultAsync(t => t.Id == r.ThreadId, ct) ?? throw new KeyNotFoundException("Conversation not found.");
        if (!thread.HasParticipant(r.SenderUserId)) throw new ForbiddenAccessException("This is not your conversation.");
        await Who(r.SenderUserId, ct); // blocks guardian-only accounts
        await EnforceRate(r.SenderUserId, ct);

        _db.Messages.Add(new Message(thread.Id, r.SenderUserId, r.Body));
        thread.Touch(r.SenderUserId);
        _notifier.Notify(thread.PeerOf(r.SenderUserId), "New message", $"{await NameOf(r.SenderUserId, ct)} replied: {thread.Subject}");
        await _db.SaveChangesAsync(ct);
        return Unit.Value;
    }

    // ---- queries ---------------------------------------------------------------------------

    public async Task<List<ThreadSummaryDto>> Handle(ListThreadsQuery r, CancellationToken ct)
    {
        var threads = await _db.MessageThreads.AsNoTracking()
            .Where(t => t.StarterUserId == r.UserId || t.OtherUserId == r.UserId).OrderByDescending(t => t.LastMessageAtUtc).Take(100).ToListAsync(ct);
        var ids = threads.Select(t => t.Id).ToList();
        var msgs = await _db.Messages.AsNoTracking().Where(m => ids.Contains(m.ThreadId)).Select(m => new { m.ThreadId, m.SenderUserId, m.Body, m.CreatedAtUtc }).ToListAsync(ct);
        var peerIds = threads.Select(t => t.PeerOf(r.UserId)).Distinct().ToList();
        var names = await _db.Users.AsNoTracking().Where(u => peerIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FirstName + " " + u.LastName, ct);

        return threads.Select(t =>
        {
            var mine = msgs.Where(m => m.ThreadId == t.Id).OrderBy(m => m.CreatedAtUtc).ToList();
            var readAt = t.LastReadBy(r.UserId);
            int unread = mine.Count(m => m.SenderUserId != r.UserId && (readAt == null || m.CreatedAtUtc > readAt));
            string last = mine.LastOrDefault()?.Body ?? "";
            return new ThreadSummaryDto(t.Id, t.Subject, t.PeerOf(r.UserId), names.GetValueOrDefault(t.PeerOf(r.UserId), "Unknown"),
                last.Length > 100 ? last[..100] + "…" : last, t.LastMessageAtUtc, unread);
        }).ToList();
    }

    public async Task<ThreadDto> Handle(GetThreadQuery r, CancellationToken ct)
    {
        var thread = await _db.MessageThreads.FirstOrDefaultAsync(t => t.Id == r.ThreadId, ct) ?? throw new KeyNotFoundException("Conversation not found.");
        if (!thread.HasParticipant(r.UserId)) throw new ForbiddenAccessException("This is not your conversation.");

        var msgs = await _db.Messages.AsNoTracking().Where(m => m.ThreadId == thread.Id).OrderBy(m => m.CreatedAtUtc).ToListAsync(ct);
        var peer = thread.PeerOf(r.UserId);
        var peerName = await NameOf(peer, ct);
        var meName = await NameOf(r.UserId, ct);

        thread.MarkRead(r.UserId); // opening a conversation reads it
        await _db.SaveChangesAsync(ct);

        return new ThreadDto(thread.Id, thread.Subject, peer, peerName,
            msgs.Select(m => new MessageDto(m.Id, m.SenderUserId, m.SenderUserId == r.UserId ? meName : peerName, m.Body, m.CreatedAtUtc, m.SenderUserId == r.UserId)).ToList());
    }

    public async Task<int> Handle(GetUnreadCountQuery r, CancellationToken ct) =>
        (await Handle(new ListThreadsQuery(r.UserId), ct)).Sum(t => t.Unread);

    public async Task<List<ContactDto>> Handle(SearchContactsQuery r, CancellationToken ct)
    {
        var me = await Who(r.UserId, ct);
        string q = (r.Search ?? "").Trim().ToLowerInvariant();
        var result = new Dictionary<Guid, ContactDto>();

        void Add(Guid id, string name, string label) { if (id != me.UserId) result.TryAdd(id, new ContactDto(id, name, label)); }
        bool Match(string name) => q.Length == 0 || name.ToLowerInvariant().Contains(q);

        // Students: their instructors and advisor.
        if (me.StudentId is Guid sid)
        {
            var instructors = await _db.Enrollments.AsNoTracking().Where(e => e.StudentId == sid && Relevant.Contains(e.Status) && e.CourseSection.InstructorId != null)
                .Select(e => new { Id = e.CourseSection.InstructorId!.Value, Name = e.CourseSection.Instructor!.FirstName + " " + e.CourseSection.Instructor!.LastName, Course = e.CourseSection.Course.Code })
                .ToListAsync(ct);
            foreach (var i in instructors.Where(i => Match(i.Name))) Add(i.Id, i.Name, $"Instructor · {i.Course}");
            var adv = await _db.Students.AsNoTracking().Where(s => s.Id == sid && s.AdvisorUserId != null).Select(s => s.AdvisorUserId).FirstOrDefaultAsync(ct);
            if (adv is Guid aid)
            {
                var name = await NameOf(aid, ct);
                if (Match(name)) Add(aid, name, "Your advisor");
            }
        }

        if (me.IsFaculty)
        {
            var students = await _db.Enrollments.AsNoTracking().Where(e => Relevant.Contains(e.Status) && e.CourseSection.InstructorId == me.UserId)
                .Select(e => new { Id = e.Student.UserId, Name = e.Student.User.FirstName + " " + e.Student.User.LastName, Course = e.CourseSection.Course.Code }).Distinct().ToListAsync(ct);
            foreach (var s in students.Where(s => Match(s.Name)).Take(50)) Add(s.Id, s.Name, $"Student · {s.Course}");
            var advisees = await _db.Students.AsNoTracking().Where(s => s.AdvisorUserId == me.UserId).Select(s => new { Id = s.UserId, Name = s.User.FirstName + " " + s.User.LastName }).ToListAsync(ct);
            foreach (var s in advisees.Where(s => Match(s.Name))) Add(s.Id, s.Name, "Your advisee");
            await AddOffice(Add, q, ct);
        }

        if (me.IsOffice)
        {
            if (q.Length >= 2)
            {
                var students = await _db.Students.AsNoTracking().Where(s => (s.User.FirstName + " " + s.User.LastName).ToLower().Contains(q) || s.StudentIdNumber.ToLower().Contains(q))
                    .Take(15).Select(s => new { Id = s.UserId, Name = s.User.FirstName + " " + s.User.LastName, s.StudentIdNumber }).ToListAsync(ct);
                foreach (var s in students) Add(s.Id, s.Name, $"Student {s.StudentIdNumber}");
                var faculty = await _db.FacultyProfiles.AsNoTracking().Where(f => (f.User.FirstName + " " + f.User.LastName).ToLower().Contains(q))
                    .Take(15).Select(f => new { Id = f.UserId, Name = f.User.FirstName + " " + f.User.LastName }).ToListAsync(ct);
                foreach (var f in faculty) Add(f.Id, f.Name, "Faculty");
            }
        }
        return result.Values.OrderBy(c => c.Name).Take(40).ToList();
    }

    private async Task AddOffice(Action<Guid, string, string> add, string q, CancellationToken ct)
    {
        var office = await _db.UserRoles.AsNoTracking().Where(ur => OfficeRoles.Contains(ur.Role.RoleType) && ur.User.IsActive)
            .Select(ur => new { ur.UserId, Name = ur.User.FirstName + " " + ur.User.LastName, Role = ur.Role.RoleType }).ToListAsync(ct);
        foreach (var o in office.Where(o => q.Length == 0 || o.Name.ToLowerInvariant().Contains(q)).Take(20)) add(o.UserId, o.Name, o.Role.ToString());
    }
}
