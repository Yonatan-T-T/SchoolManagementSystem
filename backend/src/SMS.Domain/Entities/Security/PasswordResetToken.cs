using SMS.Domain.Common;

namespace SMS.Domain.Entities.Security;

/// <summary>Single-use, short-lived password reset grant. Only the SHA-256 hash of the emailed token is stored.</summary>
public class PasswordResetToken : BaseEntity
{
    public Guid UserId { get; private set; }
    public User User { get; private set; } = null!;
    public string TokenHash { get; private set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; private set; }
    public DateTime? UsedAtUtc { get; private set; }

    private PasswordResetToken() { }

    public PasswordResetToken(Guid userId, string tokenHash, DateTime expiresAtUtc)
    {
        UserId = userId;
        TokenHash = tokenHash;
        ExpiresAtUtc = expiresAtUtc;
    }

    public bool IsUsable(DateTime utcNow) => UsedAtUtc == null && utcNow < ExpiresAtUtc;
    public void MarkUsed(DateTime utcNow) => UsedAtUtc = utcNow;
}
