using SMS.Domain.Common;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Security;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;
using SMS.Domain.ValueObjects;

namespace SMS.Domain.Entities.Finance;

public class FinancialHold : BaseEntity
{
    public Guid StudentId { get; private set; }
    public Student Student { get; private set; } = null!;

    public string Reason { get; private set; } = string.Empty;
    public Money OutstandingBalance { get; private set; }
    public Money ThresholdAmount { get; private set; }
    public DateTime PlacedAtUtc { get; private set; } = DateTime.UtcNow;
    public DateTime? AutoReleasedAtUtc { get; private set; }
    public bool IsActive { get; private set; } = true;
    public bool PlacedBySystem { get; private set; } = true;

    public Guid? ReleasedByUserId { get; private set; }
    public User? ReleasedByUser { get; private set; }
    public string? ReleaseNotes { get; private set; }

    private FinancialHold()
    {
        OutstandingBalance = Money.Zero();
        ThresholdAmount = Money.Zero();
    }

    public FinancialHold(
        Guid studentId,
        string reason,
        Money outstandingBalance,
        Money thresholdAmount,
        bool placedBySystem = true)
    {
        StudentId = studentId;
        Reason = reason.Trim();
        // Copy the values: Money is mapped as an owned type, and EF must never see one instance owned by two rows
        // (e.g. the account's CurrentBalance, or one threshold shared by every hold placed in a sweep).
        OutstandingBalance = new Money(outstandingBalance.Amount, outstandingBalance.Currency);
        ThresholdAmount = new Money(thresholdAmount.Amount, thresholdAmount.Currency);
        PlacedAtUtc = DateTime.UtcNow;
        IsActive = true;
        PlacedBySystem = placedBySystem;
    }

    public void AutoRelease(DateTime currentUtc)
    {
        IsActive = false;
        AutoReleasedAtUtc = currentUtc;
        ReleaseNotes = "Automatically lifted upon verified payment reducing balance below threshold.";
        MarkUpdated();
    }

    public void ManualRelease(Guid releasedByUserId, string notes)
    {
        IsActive = false;
        ReleasedByUserId = releasedByUserId;
        AutoReleasedAtUtc = DateTime.UtcNow;
        ReleaseNotes = notes.Trim();
        MarkUpdated();
    }
}

public class FeeWaiverRequest : BaseEntity
{
    public Guid StudentId { get; private set; }
    public Student Student { get; private set; } = null!;

    public Guid SemesterId { get; private set; }
    public Semester Semester { get; private set; } = null!;

    public Money RequestedAmount { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public string? SupportingDocUrl { get; private set; }
    public ApprovalStatus Status { get; private set; } = ApprovalStatus.Pending;

    public Guid? ApprovedByUserId { get; private set; }
    public User? ApprovedByUser { get; private set; }
    public DateTime? DecisionAtUtc { get; private set; }
    public string? DecisionNotes { get; private set; }

    private FeeWaiverRequest()
    {
        RequestedAmount = Money.Zero();
    }

    public FeeWaiverRequest(
        Guid studentId,
        Guid semesterId,
        Money requestedAmount,
        string reason,
        string? supportingDocUrl = null)
    {
        StudentId = studentId;
        SemesterId = semesterId;
        RequestedAmount = requestedAmount;
        Reason = reason.Trim();
        SupportingDocUrl = supportingDocUrl?.Trim();
        Status = ApprovalStatus.Pending;
    }

    public void Approve(Guid financeDirectorId, string? notes)
    {
        Status = ApprovalStatus.Approved;
        ApprovedByUserId = financeDirectorId;
        DecisionAtUtc = DateTime.UtcNow;
        DecisionNotes = notes?.Trim();
        MarkUpdated();
    }

    public void Reject(Guid financeDirectorId, string notes)
    {
        Status = ApprovalStatus.Rejected;
        ApprovedByUserId = financeDirectorId;
        DecisionAtUtc = DateTime.UtcNow;
        DecisionNotes = notes.Trim();
        MarkUpdated();
    }
}
