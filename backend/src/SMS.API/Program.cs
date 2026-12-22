using Microsoft.EntityFrameworkCore;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using SMS.API.Middleware;
using SMS.Application;
using SMS.Application.Common.Security;
using SMS.Domain.Enums;
using SMS.Infrastructure;
using SMS.Infrastructure.Security;

var builder = WebApplication.CreateBuilder(args);

// Ensure binding to 127.0.0.1 on port 5050 for Vite reverse proxies
if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
{
    builder.WebHost.UseUrls("http://127.0.0.1:5050");
}

// Configure Data Protection to store keys locally in the app directory to avoid Windows sandbox permission issues
var keysPath = builder.Configuration["DataProtection:KeysPath"]
    ?? Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys");
Directory.CreateDirectory(keysPath);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keysPath));

// ---- Fail fast on missing / unsafe secrets (they must never come from committed defaults in production) ----
{
    const string DevJwtMarker = "SuperSecretUniversityEnterpriseSigningKey2026";
    string? jwtSecret = builder.Configuration["JwtSettings:SecretKey"];
    string? dataKey = builder.Configuration["Security:DataProtectionKey"];
    string? dbConn = builder.Configuration.GetConnectionString("DefaultConnection");

    if (string.IsNullOrWhiteSpace(jwtSecret) || Encoding.UTF8.GetByteCount(jwtSecret) < 32)
        throw new InvalidOperationException("JwtSettings:SecretKey is missing or shorter than 32 bytes. Set JwtSettings__SecretKey.");
    if (string.IsNullOrWhiteSpace(dataKey))
        throw new InvalidOperationException("Security:DataProtectionKey is missing. Set Security__DataProtectionKey.");
    if (string.IsNullOrWhiteSpace(dbConn))
        throw new InvalidOperationException("ConnectionStrings:DefaultConnection is missing. Set ConnectionStrings__DefaultConnection.");

    if (!builder.Environment.IsDevelopment() && jwtSecret.Contains(DevJwtMarker, StringComparison.Ordinal))
        throw new InvalidOperationException("The development JWT signing key must not be used outside Development.");

    // The simulated gateway's anonymous "complete" endpoint credits student accounts without any money moving.
    // It must never be reachable on a real installation.
    if (!builder.Environment.IsDevelopment() &&
        string.Equals(builder.Configuration["Payments:Mode"], "Simulated", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("Payments:Mode=Simulated is only allowed in Development. Use Disabled until a real gateway is configured.");
}

// Add Layers
builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        // Enums travel as readable names ("Monday, Wednesday", "GoodStanding"), not magic numbers.
        o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });
builder.Services.AddHttpContextAccessor();
builder.Services.AddApplicationServices();
// University or K-12. Read only on the very first start; afterwards the school type stored in the database wins.
builder.Services.Configure<SMS.Application.Common.Institution.InstitutionOptions>(
    builder.Configuration.GetSection(SMS.Application.Common.Institution.InstitutionOptions.SectionName));
builder.Services.AddInfrastructureServices(builder.Configuration);

// Configure JWT Authentication
var jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>() ?? new JwtSettings();
byte[] key = Encoding.UTF8.GetBytes(jwtSettings.SecretKey);

builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.SaveToken = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(key),
            ValidateIssuer = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtSettings.Audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero // Strict 10-minute expiry enforcement
        };
    });

// Configure RBAC and Separation of Duties (SoD) Authorization Policies
builder.Services.AddAuthorization(options =>
{
    // Single-role requirements
    options.AddPolicy(Policies.RequireStudent, policy =>
        policy.RequireRole(UserRoleType.Student.ToString(), UserRoleType.SuperAdmin.ToString()));
    options.AddPolicy("GuardianOnly", policy =>
        policy.RequireRole(UserRoleType.Guardian.ToString()));
    options.AddPolicy("StudentOnly", policy =>
        policy.RequireRole(UserRoleType.Student.ToString(), UserRoleType.SuperAdmin.ToString()));

    options.AddPolicy(Policies.RequireTeacher, policy =>
        policy.RequireRole(UserRoleType.Teacher.ToString(), UserRoleType.SuperAdmin.ToString()));
    options.AddPolicy("TeacherOnly", policy =>
        policy.RequireRole(UserRoleType.Teacher.ToString(), UserRoleType.SuperAdmin.ToString()));

    options.AddPolicy(Policies.RequireRegistrar, policy =>
        policy.RequireRole(UserRoleType.Registrar.ToString(), UserRoleType.SuperAdmin.ToString()));
    options.AddPolicy("RegistrarOnly", policy =>
        policy.RequireRole(UserRoleType.Registrar.ToString(), UserRoleType.SuperAdmin.ToString()));

    options.AddPolicy("FacultyPortal", policy =>
        policy.RequireRole(UserRoleType.Teacher.ToString(), UserRoleType.DepartmentHead.ToString(), UserRoleType.Dean.ToString(), UserRoleType.SuperAdmin.ToString()));

    options.AddPolicy(Policies.RequireSecretary, policy =>
        policy.RequireRole(UserRoleType.Secretary.ToString(), UserRoleType.Registrar.ToString(), UserRoleType.SuperAdmin.ToString()));
    options.AddPolicy("StaffLookup", policy =>
        policy.RequireRole(
            UserRoleType.Registrar.ToString(), UserRoleType.Secretary.ToString(), UserRoleType.Cashier.ToString(),
            UserRoleType.FinanceOfficer.ToString(), UserRoleType.FinanceDirector.ToString(), UserRoleType.SuperAdmin.ToString()));
    options.AddPolicy("StaffOnly", policy =>
        policy.RequireRole(UserRoleType.Teacher.ToString(), UserRoleType.Secretary.ToString(), UserRoleType.Registrar.ToString(), UserRoleType.DepartmentHead.ToString(), UserRoleType.Dean.ToString(), UserRoleType.SuperAdmin.ToString()));

    options.AddPolicy(Policies.RequireCashier, policy =>
        policy.RequireRole(UserRoleType.Cashier.ToString(), UserRoleType.SuperAdmin.ToString()));
    options.AddPolicy("CashierOnly", policy =>
        policy.RequireRole(UserRoleType.Cashier.ToString(), UserRoleType.SuperAdmin.ToString()));

    options.AddPolicy(Policies.RequireFinanceManager, policy =>
        policy.RequireRole(UserRoleType.FinanceOfficer.ToString(), UserRoleType.FinanceDirector.ToString(), UserRoleType.SuperAdmin.ToString()));
    options.AddPolicy("FinanceOnly", policy =>
        policy.RequireRole(UserRoleType.FinanceOfficer.ToString(), UserRoleType.FinanceDirector.ToString(), UserRoleType.Cashier.ToString(), UserRoleType.SuperAdmin.ToString()));

    options.AddPolicy(Policies.RequireDepartmentHead, policy =>
        policy.RequireRole(UserRoleType.DepartmentHead.ToString(), UserRoleType.Dean.ToString(), UserRoleType.SuperAdmin.ToString()));

    options.AddPolicy(Policies.RequireDean, policy =>
        policy.RequireRole(UserRoleType.Dean.ToString(), UserRoleType.AcademicVP.ToString(), UserRoleType.SuperAdmin.ToString()));

    options.AddPolicy(Policies.RequireManagement, policy =>
        policy.RequireRole(
            UserRoleType.DepartmentHead.ToString(),
            UserRoleType.Dean.ToString(),
            UserRoleType.AcademicVP.ToString(),
            UserRoleType.FinanceDirector.ToString(),
            UserRoleType.SuperAdmin.ToString()));
    options.AddPolicy("ReportsAccess", policy =>
        policy.RequireRole(
            UserRoleType.Registrar.ToString(),
            UserRoleType.DepartmentHead.ToString(),
            UserRoleType.Dean.ToString(),
            UserRoleType.AcademicVP.ToString(),
            UserRoleType.SuperAdmin.ToString()));
    options.AddPolicy("Messaging", policy => policy.RequireAuthenticatedUser().RequireAssertion(ctx => !ctx.User.IsInRole(UserRoleType.Guardian.ToString()) || ctx.User.Claims.Count(c => c.Type == System.Security.Claims.ClaimTypes.Role) > 1));
    options.AddPolicy("DisciplineReport", policy =>
        policy.RequireRole(
            UserRoleType.Teacher.ToString(),
            UserRoleType.DepartmentHead.ToString(),
            UserRoleType.Dean.ToString(),
            UserRoleType.AcademicVP.ToString(),
            UserRoleType.Registrar.ToString(),
            UserRoleType.SuperAdmin.ToString()));
    options.AddPolicy("DisciplineBoard", policy =>
        policy.RequireRole(
            UserRoleType.Dean.ToString(),
            UserRoleType.AcademicVP.ToString(),
            UserRoleType.Registrar.ToString(),
            UserRoleType.SuperAdmin.ToString()));
    options.AddPolicy("DisciplineAppeal", policy =>
        policy.RequireRole(UserRoleType.AcademicVP.ToString(), UserRoleType.SuperAdmin.ToString()));
    options.AddPolicy("EvaluationOversight", policy =>
        policy.RequireRole(
            UserRoleType.DepartmentHead.ToString(),
            UserRoleType.Dean.ToString(),
            UserRoleType.AcademicVP.ToString(),
            UserRoleType.SuperAdmin.ToString()));
    options.AddPolicy("ManagementOnly", policy =>
        policy.RequireRole(
            UserRoleType.DepartmentHead.ToString(),
            UserRoleType.Dean.ToString(),
            UserRoleType.AcademicVP.ToString(),
            UserRoleType.FinanceDirector.ToString(),
            UserRoleType.SuperAdmin.ToString()));

    // Separation of Duties Policies
    options.AddPolicy(Policies.CanRecordPayments, policy =>
        policy.RequireRole(UserRoleType.Cashier.ToString(), UserRoleType.SuperAdmin.ToString()));

    options.AddPolicy(Policies.CanVerifyPayments, policy =>
        policy.RequireRole(UserRoleType.Cashier.ToString(), UserRoleType.FinanceOfficer.ToString(), UserRoleType.FinanceDirector.ToString(), UserRoleType.SuperAdmin.ToString()));

    options.AddPolicy(Policies.CanApproveWaivers, policy =>
        policy.RequireRole(UserRoleType.FinanceDirector.ToString(), UserRoleType.Dean.ToString(), UserRoleType.SuperAdmin.ToString()));

    options.AddPolicy(Policies.CanReversePayments, policy =>
        policy.RequireRole(UserRoleType.FinanceDirector.ToString(), UserRoleType.SuperAdmin.ToString()));

    options.AddPolicy(Policies.CanConfigureCalendar, policy =>
        policy.RequireRole(UserRoleType.Registrar.ToString(), UserRoleType.SuperAdmin.ToString()));

    options.AddPolicy(Policies.CanSubmitGrades, policy =>
        policy.RequireRole(UserRoleType.Teacher.ToString(), UserRoleType.SuperAdmin.ToString()));

    options.AddPolicy(Policies.CanApproveGradeChange, policy =>
        policy.RequireRole(UserRoleType.Registrar.ToString(), UserRoleType.Dean.ToString(), UserRoleType.SuperAdmin.ToString()));
});

// CORS: explicit origins from configuration (Cors:AllowedOrigins); in Development any localhost port is allowed.
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowMonorepoOrigins", policy =>
    {
        policy.SetIsOriginAllowed(origin =>
            {
                if (string.IsNullOrEmpty(origin)) return false;
                if (allowedOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase)) return true;
                if (!builder.Environment.IsDevelopment()) return false;
                return Uri.TryCreate(origin, UriKind.Absolute, out var uri) &&
                       (uri.Host == "localhost" || uri.Host == "127.0.0.1");
            })
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials(); // Required for HttpOnly refresh token cookie
    });
});

// Rate limiting: strict on credential endpoints, generous globally, partitioned per user or client IP.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // Credential endpoints: a coarse per-IP ceiling sized for hundreds of students behind one school NAT address
    // logging in at the start of class. Per-account lockout (5 failures / 15 min) is the real brute-force defence.
    options.AddPolicy("auth", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 300, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

    // Anonymous application intake: a handful per hour per address stops form spam without blocking real applicants.
    options.AddPolicy("public-apply", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromHours(1), QueueLimit = 0 }));

    // JwtBearer maps the "sub" claim to ClaimTypes.NameIdentifier on the way in, so read that first. Reading "sub" alone
    // returned null for everyone and put every signed-in user into one shared bucket.
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.User.Identity?.IsAuthenticated == true &&
            (httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier) ?? httpContext.User.FindFirst("sub")) is { } subject
                ? "u:" + subject.Value
                : "ip:" + httpContext.Connection.RemoteIpAddress,
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 600, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

// Only trust X-Forwarded-* when the deployment says it sits behind a known reverse proxy.
if (builder.Configuration.GetValue("Security:TrustForwardedHeaders", false))
{
    builder.Services.Configure<ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        // Browser -> gateway (Caddy) -> portal nginx -> API: two trusted hops. Entries are only honoured while the
        // sender is a known proxy, so a client cannot forge its own address.
        o.ForwardLimit = builder.Configuration.GetValue("Security:ForwardLimit", 2);
        o.KnownIPNetworks.Clear();
        o.KnownProxies.Clear();
        // Only the proxies listed in Security:KnownProxies may set X-Forwarded-*; anyone else's header is ignored.
        foreach (var proxy in builder.Configuration.GetSection("Security:KnownProxies").Get<string[]>() ?? Array.Empty<string>())
            o.KnownProxies.Add(System.Net.IPAddress.Parse(proxy));
        // Proxy addresses are not fixed inside container networks, so a CIDR range (e.g. the compose network) may be trusted instead.
        foreach (var cidr in builder.Configuration.GetSection("Security:KnownNetworks").Get<string[]>() ?? Array.Empty<string>())
            o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(cidr));
    });
}

// Swagger / OpenAPI with Bearer Authorization
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "University Management System API (SMS/LMS)",
        Version = "v1",
        Description = "Enterprise-grade RESTful API with Argon2id, JWT, RBAC/ABAC, and Double-Entry Tuition Ledger."
    });

    c.SupportNonNullableReferenceTypes();
    c.SchemaFilter<RequireNonNullableSchemaFilter>();
    // Short, stable schema names (CourseSectionDto, not SMS.Application.Features...CourseSectionDto) so generated
    // clients are readable. Falls back to the full name if two types would collide.
    c.CustomSchemaIds(type => type.IsNested ? type.FullName?.Replace("+", ".") : type.Name);
    c.MapType<DateOnly>(() => new OpenApiSchema { Type = "string", Format = "date" });
    c.MapType<TimeOnly>(() => new OpenApiSchema { Type = "string", Format = "time" });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Format: 'Bearer {token}'",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// Middleware Pipeline Order
if (builder.Configuration.GetValue("Security:TrustForwardedHeaders", false))
{
    app.UseForwardedHeaders();
}

app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseMiddleware<GlobalExceptionHandlerMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "SMS API v1");
        c.RoutePrefix = "swagger";
    });

    // Automatic Development Database Seeding (Non-blocking background check)
    _ = Task.Run(async () =>
    {
        try
        {
            await Task.Delay(1000); // Give the web server 1 second to start listening first
            using var scope = app.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SMS.Infrastructure.Persistence.SMSDbContext>();
            var seeder = scope.ServiceProvider.GetRequiredService<SMS.Infrastructure.Persistence.DatabaseSeeder>();
            var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

            // A cold first connection to the Docker Postgres can take well over 5s on Windows;
            // too short a budget silently skipped seeding and the encryption backfill.
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            bool canConnect;
            try { canConnect = await context.Database.CanConnectAsync(cts.Token); }
            catch (OperationCanceledException) { canConnect = false; }
            if (canConnect)
            {
                await seeder.SeedAsync();
                await SMS.Infrastructure.Persistence.SensitiveColumnBackfill.RunAsync(context);
            }
            else
            {
                logger.LogWarning("Database is not reachable on localhost:5433 yet. Start the PostgreSQL container with 'docker-compose up -d' to enable persistence.");
            }
        }
        catch (Exception ex)
        {
            var logger = app.Services.GetRequiredService<ILogger<Program>>();
            logger.LogError(ex, "Development database migration/seeding FAILED: {Message}. If the Docker volume predates migrations, reset it with: docker compose down -v", ex.Message);
        }
    });
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

// Schema management: opt-in automatic migrations for non-development deployments (single-instance school installs).
// Development applies migrations through the seeder above.
if (!app.Environment.IsDevelopment() && app.Configuration.GetValue("Database:MigrateOnStartup", false))
{
    using var migrationScope = app.Services.CreateScope();
    var migrationDb = migrationScope.ServiceProvider.GetRequiredService<SMS.Infrastructure.Persistence.SMSDbContext>();
    await migrationDb.Database.MigrateAsync();
}

// Encrypt any sensitive values stored before column encryption existed (no-op once done).
if (!app.Environment.IsDevelopment())
{
    using var backfillScope = app.Services.CreateScope();
    var backfillDb = backfillScope.ServiceProvider.GetRequiredService<SMS.Infrastructure.Persistence.SMSDbContext>();
    int encryptedRows = await SMS.Infrastructure.Persistence.SensitiveColumnBackfill.RunAsync(backfillDb);
    if (encryptedRows > 0)
        app.Services.GetRequiredService<ILogger<Program>>().LogWarning("Encrypted sensitive columns for {Count} existing user(s).", encryptedRows);

    // Fix the school type (Institution:Mode) on first start; later starts keep the stored value.
    var institution = await SMS.Application.Common.Institution.InstitutionSettingsInitializer.EnsureAsync(
        backfillDb, app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<SMS.Application.Common.Institution.InstitutionOptions>>().Value);
    app.Services.GetRequiredService<SMS.Application.Common.Institution.IInstitutionSettingsProvider>().Invalidate();
    app.Services.GetRequiredService<ILogger<Program>>().LogInformation("School type: {Mode}", institution.Mode);
}

// First-run bootstrap (opt-in: only when both variables are set, in any environment; demo seeding is Development-only): creates the roles and ONE SuperAdmin
// from Bootstrap:AdminEmail / Bootstrap:AdminPassword, only while no SuperAdmin exists. Remove the variables afterwards.
// SuperAdmin must enrol MFA at first sign-in, so a leaked bootstrap password alone is not enough to get in.
if (!string.IsNullOrWhiteSpace(app.Configuration["Bootstrap:AdminEmail"]) &&
    !string.IsNullOrWhiteSpace(app.Configuration["Bootstrap:AdminPassword"]))
{
    using var bootScope = app.Services.CreateScope();
    var bootDb = bootScope.ServiceProvider.GetRequiredService<SMS.Infrastructure.Persistence.SMSDbContext>();
    var hasher = bootScope.ServiceProvider.GetRequiredService<SMS.Application.Common.Interfaces.IPasswordHasher>();
    var bootLog = app.Services.GetRequiredService<ILogger<Program>>();

    string adminEmail = app.Configuration["Bootstrap:AdminEmail"]!.Trim();
    string adminPassword = app.Configuration["Bootstrap:AdminPassword"]!;
    if (adminPassword.Length < 12)
        throw new InvalidOperationException("Bootstrap:AdminPassword must be at least 12 characters.");

    var existingRoles = await bootDb.Roles.ToDictionaryAsync(r => r.RoleType);
    foreach (var roleType in Enum.GetValues<UserRoleType>())
    {
        if (!existingRoles.ContainsKey(roleType))
        {
            var role = new SMS.Domain.Entities.Security.Role(roleType, $"{roleType} system role.");
            bootDb.Roles.Add(role);
            existingRoles[roleType] = role;
        }
    }
    await bootDb.SaveChangesAsync();

    bool hasSuperAdmin = await bootDb.UserRoles.AnyAsync(ur => ur.Role.RoleType == UserRoleType.SuperAdmin);
    if (!hasSuperAdmin)
    {
        var admin = new SMS.Domain.Entities.Security.User(adminEmail, hasher.HashPassword(adminPassword), "System", "Administrator");
        bootDb.Users.Add(admin);
        bootDb.UserRoles.Add(new SMS.Domain.Entities.Security.UserRole(admin.Id, existingRoles[UserRoleType.SuperAdmin].Id));
        await bootDb.SaveChangesAsync();
        bootLog.LogWarning("Bootstrap SuperAdmin {Email} created. Remove Bootstrap__AdminPassword from the environment.", adminEmail);
    }
}

app.UseCors("AllowMonorepoOrigins");

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.UseMiddleware<MandatoryMfaMiddleware>();

// After authentication/authorization: replayed responses are scoped to the signed-in user and never served to
// a caller who could not have made the original request.
app.UseMiddleware<IdempotencyMiddleware>();

app.MapControllers();

app.MapGet("/", () => Results.Redirect("/swagger"));

// Liveness: process is up. Readiness: database is reachable.
app.MapGet("/api/health", () => Results.Ok(new
{
    status = "Healthy",
    timestamp = DateTime.UtcNow
})).WithName("HealthCheck");

app.MapGet("/api/health/ready", async (SMS.Infrastructure.Persistence.SMSDbContext db, CancellationToken ct) =>
{
    bool canConnect = await db.Database.CanConnectAsync(ct);
    return canConnect
        ? Results.Ok(new { status = "Ready" })
        : Results.Json(new { status = "DatabaseUnavailable" }, statusCode: StatusCodes.Status503ServiceUnavailable);
}).WithName("ReadinessCheck");

app.Run();
