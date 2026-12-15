using SMS.Infrastructure.Persistence;

namespace SMS.UnitTests.Integration;

public class MigrationGuardTests
{
    /// <summary>
    /// The SQLite harness builds its schema from the live model (EnsureCreated), so it can never notice a missing
    /// migration. This test uses the real Npgsql provider (no connection is opened) and compares the model against
    /// the migration snapshot: if someone changes an entity without running `dotnet ef migrations add`, it fails.
    /// </summary>
    [Fact]
    public void ModelMatchesMigrationSnapshot()
    {
        using var db = new SMSDbContextFactory().CreateDbContext([]);
        Assert.False(
            Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.HasPendingModelChanges(db.Database),
            "Entity model has changes not covered by a migration. Run: dotnet ef migrations add <Name> --project src/SMS.Infrastructure --startup-project src/SMS.Infrastructure");
    }
}
