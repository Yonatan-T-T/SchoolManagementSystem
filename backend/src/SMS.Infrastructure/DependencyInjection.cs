using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SMS.Application.Common.Interfaces;
using SMS.Domain.Interfaces;
using SMS.Infrastructure.Persistence;
using SMS.Infrastructure.Persistence.Interceptors;
using SMS.Infrastructure.Security;
using SMS.Infrastructure.Security.Authorization;
using SMS.Infrastructure.Services;

namespace SMS.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // JWT configuration options
        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));
        services.Configure<SMS.Infrastructure.Security.DocumentSigningSettings>(configuration.GetSection(SMS.Infrastructure.Security.DocumentSigningSettings.SectionName));

        // Core security services
        services.AddSingleton<IPasswordHasher, Argon2idPasswordHasher>();
        services.AddSingleton<IDocumentSigner, SMS.Infrastructure.Security.DocumentSigner>();
        services.AddSingleton<SMS.Application.Features.OnlinePayments.IPaymentGateway, SMS.Infrastructure.Services.SimulatedPaymentGateway>();
        services.AddScoped<IAccountMailer, SMS.Infrastructure.Services.AccountMailer>();
        services.AddSingleton<ITotpService, TotpService>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddSingleton<ISensitiveDataProtector, AesSensitiveDataProtector>();
        services.AddScoped<ICurrentUserService, CurrentUserService>();

        // File validation and storage services
        services.AddSingleton<IFileValidationService, FileValidationService>();
        services.AddSingleton<IFileStorageService, LocalFileStorageService>();

        // Background Workers
        services.AddHostedService<FinancialHoldBackgroundWorker>();
        services.AddHostedService<WaitlistExpiryWorker>();
        services.AddHostedService<IdempotencyCleanupWorker>();

        // Interceptors
        services.AddScoped<AuditLogInterceptor>();

        // Database Configuration with Npgsql (PostgreSQL)
        string connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");

        services.AddDbContext<SMSDbContext>((sp, options) =>
        {
            var auditInterceptor = sp.GetRequiredService<AuditLogInterceptor>();
            options.AddInterceptors(auditInterceptor);

            options.UseNpgsql(connectionString, npgsqlOptions =>
            {
                npgsqlOptions.MigrationsAssembly(typeof(SMSDbContext).Assembly.FullName);
            });
        });

        services.AddScoped<ISMSDbContext>(provider => provider.GetRequiredService<SMSDbContext>());
        services.AddScoped<IUnitOfWork>(provider => provider.GetRequiredService<SMSDbContext>());
        services.AddScoped<DatabaseSeeder>();

        // ABAC Authorization Handlers
        services.AddScoped<IAuthorizationHandler, MustOwnStudentResourceHandler>();
        services.AddScoped<IAuthorizationHandler, MustBeAssignedSectionInstructorHandler>();

        return services;
    }
}
