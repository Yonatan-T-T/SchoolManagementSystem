using SMS.Domain.Common;

namespace SMS.Domain.Entities.Students;

public enum IncidentCategory { AcademicIntegrity = 1, Conduct = 2, Safety = 3, Harassment = 4, Property = 5, Other = 6 }
public enum IncidentStatus { Reported = 1, Decided = 2, Dismissed = 3, Appealed = 4, Overturned = 5 }
public enum Sanction { None = 0, Warning = 1, Probation = 2, Suspension = 3, Expulsion = 4 }

/// <summary>
/// A conduct case with due process: reported, the student may respond, the board decides, the student may appeal,
/// and a different senior officer decides the appeal.
/// </summary>
public class DisciplinaryIncident : BaseEntity, IConcurrencyAware
{
    public static readonly TimeSpan AppealWindow = TimeSpan.FromDays(14);

    public Guid StudentId { get; private set; }
    public Student Student { get; private set; } = null!;
    public Guid ReportedByUserId { get; private set; }
    public DateOnly OccurredOn { get; private set; }
    public IncidentCategory Category { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public IncidentStatus Status { get; private set; } = IncidentStatus.Reported;

    public string? StudentStatement { get; private set; }
    public DateTime? StatementAtUtc { get; private set; }

    public Sanction Sanction { get; private set; } = Sanction.None;
    public string? DecisionNotes { get; private set; }
    public DateOnly? SanctionStart { get; private set; }
    public DateOnly? SanctionEnd { get; private set; }
    public Guid? DecidedByUserId { get; private set; }
    public DateTime? DecidedAtUtc { get; private set; }

    public string? AppealGrounds { get; private set; }
    public DateTime? AppealedAtUtc { get; private set; }
    public Guid? AppealDecidedByUserId { get; private set; }
    public DateTime? AppealDecidedAtUtc { get; private set; }
    public string? AppealNotes { get; private set; }
    public bool? AppealUpheldSanction { get; private set; }

    public byte[] RowVersion { get; set; } = [];

    private DisciplinaryIncident() { }

    public DisciplinaryIncident(Guid studentId, Guid reportedByUserId, DateOnly occurredOn, IncidentCategory category, string description)
    {
        StudentId = studentId;
        ReportedByUserId = reportedByUserId;
        OccurredOn = occurredOn;
        Category = category;
        Description = description.Trim();
    }

    public void AddStatement(string text)
    {
        if (Status != IncidentStatus.Reported) throw new InvalidOperationException("A response can only be added before the board decides.");
        StudentStatement = text.Trim();
        StatementAtUtc = DateTime.UtcNow;
        MarkUpdated();
    }

    public void Decide(Guid userId, Sanction sanction, string? notes, DateOnly? start, DateOnly? end)
    {
        if (Status != IncidentStatus.Reported) throw new InvalidOperationException($"A {Status} case cannot be decided.");
        if (sanction == Sanction.Suspension && (start is null || end is null || end < start))
            throw new ArgumentException("A suspension needs a start date and an end date on or after it.");
        DecidedByUserId = userId;
        DecidedAtUtc = DateTime.UtcNow;
        DecisionNotes = notes?.Trim();
        Sanction = sanction;
        SanctionStart = sanction == Sanction.Suspension ? start : null;
        SanctionEnd = sanction == Sanction.Suspension ? end : null;
        Status = IncidentStatus.Decided;
        MarkUpdated();
    }

    public void Dismiss(Guid userId, string? notes)
    {
        if (Status != IncidentStatus.Reported) throw new InvalidOperationException($"A {Status} case cannot be dismissed.");
        DecidedByUserId = userId; DecidedAtUtc = DateTime.UtcNow; DecisionNotes = notes?.Trim(); Sanction = Sanction.None;
        Status = IncidentStatus.Dismissed;
        MarkUpdated();
    }

    public bool CanAppeal(DateTime nowUtc) =>
        Status == IncidentStatus.Decided && AppealedAtUtc == null && Sanction != Sanction.None && DecidedAtUtc.HasValue && nowUtc <= DecidedAtUtc.Value + AppealWindow;

    public void Appeal(string grounds, DateTime nowUtc)
    {
        if (!CanAppeal(nowUtc)) throw new InvalidOperationException("This decision cannot be appealed (no sanction, already appealed, or the 14-day window has passed).");
        AppealGrounds = grounds.Trim();
        AppealedAtUtc = nowUtc;
        Status = IncidentStatus.Appealed;
        MarkUpdated();
    }

    public void DecideAppeal(Guid userId, bool uphold, string? notes)
    {
        if (Status != IncidentStatus.Appealed) throw new InvalidOperationException("There is no open appeal.");
        if (userId == DecidedByUserId) throw new InvalidOperationException("An appeal must be decided by someone other than the original decision-maker.");
        AppealDecidedByUserId = userId; AppealDecidedAtUtc = DateTime.UtcNow; AppealNotes = notes?.Trim(); AppealUpheldSanction = uphold;
        // Upheld: the sanction stands and the case is final. Overturned: the sanction is void.
        Status = uphold ? IncidentStatus.Decided : IncidentStatus.Overturned;
        MarkUpdated();
    }

    /// <summary>True while this case stops the student from registering. A sanction stays in force while it is being appealed.</summary>
    public bool BlocksRegistration(DateOnly today) => (Status == IncidentStatus.Decided || Status == IncidentStatus.Appealed) && Sanction switch
    {
        Sanction.Expulsion => true,
        Sanction.Suspension => SanctionStart <= today && today <= SanctionEnd,
        _ => false,
    };
}
