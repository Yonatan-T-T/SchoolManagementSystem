using Microsoft.EntityFrameworkCore;

namespace SMS.Infrastructure.Persistence;

/// <summary>
/// Encrypts sensitive values that were stored before column encryption was switched on. Safe to run on every start:
/// it only touches rows whose value does not yet carry the "enc$" ciphertext prefix.
/// </summary>
public static class SensitiveColumnBackfill
{
    public static async Task<int> RunAsync(SMSDbContext db, CancellationToken ct = default)
    {
        if (!db.EncryptsSensitiveColumns) return 0;

        // Raw SQL sees the stored value; a LINQ filter would compare against the decrypted one.
        var ids = await db.Database.SqlQueryRaw<Guid>(
            "SELECT \"Id\" AS \"Value\" FROM \"Users\" " +
            "WHERE (\"NationalId\" IS NOT NULL AND \"NationalId\" NOT LIKE 'enc$%') " +
            "   OR (\"MfaSecret\" IS NOT NULL AND \"MfaSecret\" NOT LIKE 'enc$%')")
            .ToListAsync(ct);
        if (ids.Count == 0) return 0;

        var users = await db.Users.Where(u => ids.Contains(u.Id)).ToListAsync(ct);
        foreach (var user in users)
        {
            // Values read back as plaintext; marking them modified writes them through the encrypting converter.
            if (user.NationalId != null) db.Entry(user).Property(u => u.NationalId).IsModified = true;
            if (user.MfaSecret != null) db.Entry(user).Property(u => u.MfaSecret).IsModified = true;
        }
        await db.SaveChangesAsync(ct);
        return users.Count;
    }
}
