using SMS.Domain.Common;

namespace SMS.Domain.Entities.Security;

public class User : BaseEntity, IConcurrencyAware
{
    public string Email { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public string? PhoneNumber { get; private set; }
    public string? NationalId { get; private set; }
    public bool IsActive { get; private set; } = true;
    public bool IsMfaEnabled { get; private set; } = false;
    public string? MfaSecret { get; private set; }
    public int FailedLoginCount { get; private set; }
    public DateTime? LockoutEndUtc { get; private set; }
    public DateTime? LastLoginAtUtc { get; private set; }
    public byte[] RowVersion { get; set; } = [];

    // Navigation collections
    public ICollection<UserRole> UserRoles { get; private set; } = new List<UserRole>();
    public ICollection<RefreshToken> RefreshTokens { get; private set; } = new List<RefreshToken>();

    private User() { } // EF Core

    public User(string email, string passwordHash, string firstName, string lastName, string? phoneNumber = null, string? nationalId = null)
    {
        Email = email.Trim().ToLowerInvariant();
        PasswordHash = passwordHash;
        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        PhoneNumber = phoneNumber?.Trim();
        NationalId = nationalId?.Trim();
        IsActive = true;
    }

    public User(Guid id, string email, string passwordHash, string firstName, string lastName, string? phoneNumber = null, string? nationalId = null)
        : this(email, passwordHash, firstName, lastName, phoneNumber, nationalId)
    {
        Id = id;
    }

    public string FullName => $"{FirstName} {LastName}".Trim();

    public void UpdatePassword(string newHash)
    {
        PasswordHash = newHash;
        MarkUpdated();
    }

    public void UpdateProfile(string firstName, string lastName, string? phoneNumber, string? nationalId)
    {
        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        PhoneNumber = phoneNumber?.Trim();
        NationalId = nationalId?.Trim();
        MarkUpdated();
    }

    public void EnableMfa(string secret)
    {
        MfaSecret = secret;
        IsMfaEnabled = true;
        MarkUpdated();
    }

    public void DisableMfa()
    {
        MfaSecret = null;
        IsMfaEnabled = false;
        MarkUpdated();
    }

    public bool IsLockedOut(DateTime utcNow) => LockoutEndUtc.HasValue && LockoutEndUtc.Value > utcNow;

    /// <summary>Records a failed password attempt and locks the account once the threshold is reached.</summary>
    public void RegisterFailedLogin(DateTime utcNow, int maxAttempts, TimeSpan lockoutDuration)
    {
        FailedLoginCount++;
        if (FailedLoginCount >= maxAttempts)
        {
            LockoutEndUtc = utcNow.Add(lockoutDuration);
            FailedLoginCount = 0;
        }
        MarkUpdated();
    }

    public void RegisterSuccessfulLogin(DateTime utcNow)
    {
        FailedLoginCount = 0;
        LockoutEndUtc = null;
        LastLoginAtUtc = utcNow;
        MarkUpdated();
    }

    public void SetActive(bool active)
    {
        IsActive = active;
        MarkUpdated();
    }
}
