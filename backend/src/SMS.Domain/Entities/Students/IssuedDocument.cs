using SMS.Domain.Common;

namespace SMS.Domain.Entities.Students;

public enum DocumentType
{
    Transcript = 1,
    EnrollmentLetter = 2,
    /// <summary>K-12: a semester report card.</summary>
    ReportCard = 3
}

/// <summary>
/// A record of an official document the system issued. The printed document carries <see cref="Code"/> (as text and QR),
/// and anyone can check it against this row. <see cref="Signature"/> is an HMAC of <see cref="Payload"/> so edits to the stored facts are detectable.
/// </summary>
public class IssuedDocument : BaseEntity
{
    public string Code { get; private set; } = string.Empty;
    public DocumentType Type { get; private set; }
    public Guid StudentId { get; private set; }
    public string Payload { get; private set; } = string.Empty;
    public string Signature { get; private set; } = string.Empty;
    public Guid? IssuedByUserId { get; private set; }
    public bool IsRevoked { get; private set; }
    public string? RevokedReason { get; private set; }
    public DateTime? RevokedAtUtc { get; private set; }

    private IssuedDocument() { }

    public IssuedDocument(string code, DocumentType type, Guid studentId, string payload, string signature, Guid? issuedByUserId)
    {
        Code = code;
        Type = type;
        StudentId = studentId;
        Payload = payload;
        Signature = signature;
        IssuedByUserId = issuedByUserId;
    }

    public void Revoke(string reason)
    {
        IsRevoked = true;
        RevokedReason = reason.Trim();
        RevokedAtUtc = DateTime.UtcNow;
        MarkUpdated();
    }
}
