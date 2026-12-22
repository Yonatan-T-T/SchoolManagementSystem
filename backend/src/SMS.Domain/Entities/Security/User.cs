using SMS.Domain.Common;

namespace SMS.Domain.Entities.Security;

public class User : BaseEntity, IConcurrencyAware
{
    /// <summary>Optional for pupils and guardians in a school (they sign in with a student ID or phone number); staff always have one.</summary>
    public string? Email { get; private set; }

    /// <summary>
    /// Another sign-in name, unique when set: a guardian's phone number in +251 form. Pupils sign in with their student ID, which is
    /// looked up on the student record.
    /// </summary>
    public string? Username { get; private set; }

    /// <summary>The password is a one-time password from the school: no access is given until the person chooses their own.</summary>
    public bool MustChangePassword { get; private set; }
    public DateTime? TemporaryPasswordExpiresAtUtc { get; private set; }
    public string PasswordHash { get; private set; } = string.Empty;
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public string? PhoneNumber { get; private set; }
    public string? NationalId { get; private set; }
    public bool IsActive { get; private set; } = true;
    public bool IsMfaEnabled { get; private set; } = false;
    public string? MfaSecret { get; private set; }
    /// <summary>The TOTP time-step of the last accepted code. A code for this step or an earlier one is refused (no replay).</summary>
    public long? MfaLastUsedStep { get; private set; }
    public int FailedLoginCount { get; private set; }
    public DateTime? LockoutEndUtc { get; private set; }
    public DateTime? LastLoginAtUtc { get; private set; }
    public byte[] RowVersion { get; set; } = [];

    // Navigation collections
    public ICollection<UserRole> UserRoles { get; private set; } = new List<UserRole>();
    public ICollection<RefreshToken> RefreshTokens { get; private set; } = new List<RefreshToken>();

    private User() { } // EF Core

    public User(string? email, string passwordHash, string firstName, string lastName, string? phoneNumber = null, string? nationalId = null)
    {
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
        PasswordHash = passwordHash;
        FirstName = firstName.Trim();
        LastName = lastName.Trim();
        PhoneNumber = phoneNumber?.Trim();
        NationalId = nationalId?.Trim();
        IsActive = true;
    }

    public User(Guid id, string? email, string passwordHash, string firstName, string lastName, string? phoneNumber = null, string? nationalId = null)
        : this(email, passwordHash, firstName, lastName, phoneNumber, nationalId)
    {
        Id = id;
    }

    public string FullName => $"{FirstName} {LastName}".Trim();

    public void UpdatePassword(string newHash)
    {
        PasswordHash = newHash;
        MustChangePassword = false;
        TemporaryPasswordExpiresAtUtc = null;
        MarkUpdated();
    }

    /// <summary>A password the school hands over on a sign-in slip. It works only to choose a new password, and only until it expires.</summary>
    public void SetTemporaryPassword(string hash, DateTime expiresAtUtc)
    {
        PasswordHash = hash;
        MustChangePassword = true;
        TemporaryPasswordExpiresAtUtc = expiresAtUtc;
        FailedLoginCount = 0;
        LockoutEndUtc = null;
        MarkUpdated();
    }

    public bool TemporaryPasswordExpired(DateTime utcNow) =>
        MustChangePassword && TemporaryPasswordExpiresAtUtc.HasValue && TemporaryPasswordExpiresAtUtc.Value <= utcNow;

    public void SetUsername(string? username)
    {
        Username = string.IsNullOrWhiteSpace(username) ? null : username.Trim();
        MarkUpdated();
    }

    public void SetEmail(string? email)
    {
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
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

    public void EnableMfa(string secret, long? verifiedStep = null)
    {
        MfaSecret = secret;
        IsMfaEnabled = true;
        MfaLastUsedStep = verifiedStep;
        MarkUpdated();
    }

    public void DisableMfa()
    {
        MfaSecret = null;
        IsMfaEnabled = false;
        MfaLastUsedStep = null;
        MarkUpdated();
    }

    /// <summary>Accepts a verified TOTP step once. Returns false if that code (or an older one) was already used.</summary>
    public bool TryConsumeMfaStep(long step)
    {
        if (MfaLastUsedStep.HasValue && step <= MfaLastUsedStep.Value) return false;
        MfaLastUsedStep = step;
        MarkUpdated();
        return true;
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

    public void ClearFailedLogins()
    {
        FailedLoginCount = 0;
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
