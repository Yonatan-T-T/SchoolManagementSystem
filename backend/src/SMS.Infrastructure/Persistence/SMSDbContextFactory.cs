using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SMS.Infrastructure.Persistence;

/// <summary>
/// Used only by `dotnet ef` tooling (migrations add / script / update). Reads SMS_MIGRATIONS_CONNECTION when set;
/// otherwise a local development connection that is never used at runtime.
/// </summary>
public class SMSDbContextFactory : IDesignTimeDbContextFactory<SMSDbContext>
{
    public SMSDbContext CreateDbContext(string[] args)
    {
        string connection = Environment.GetEnvironmentVariable("SMS_MIGRATIONS_CONNECTION")
            ?? "Host=localhost;Port=5433;Database=sms_enterprise;Username=postgres;Password=postgres";

        var options = new DbContextOptionsBuilder<SMSDbContext>()
            .UseNpgsql(connection, o => o.MigrationsAssembly(typeof(SMSDbContext).Assembly.FullName))
            .Options;

        return new SMSDbContext(options);
    }
}
