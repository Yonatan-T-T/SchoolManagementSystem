using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using SMS.Application.Common.Interfaces;

namespace SMS.Infrastructure.Security;

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IServiceProvider _serviceProvider;

    private Guid? _cachedStudentId;
    private Guid? _cachedFacultyId;
    private Guid? _cachedDeptId;
    private bool _resolvedIds;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor, IServiceProvider serviceProvider)
    {
        _httpContextAccessor = httpContextAccessor;
        _serviceProvider = serviceProvider;
    }

    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    public Guid? UserId
    {
        get
        {
            var claim = User?.FindFirst(ClaimTypes.NameIdentifier)?.Value
                        ?? User?.FindFirst("sub")?.Value;

            return Guid.TryParse(claim, out var id) ? id : null;
        }
    }

    public string? Email => User?.FindFirst(ClaimTypes.Email)?.Value ?? User?.FindFirst("email")?.Value;

    public string? Role => Roles.FirstOrDefault();

    public string? IpAddress
    {
        get
        {
            var context = _httpContextAccessor.HttpContext;
            if (context == null) return null;

            // Forwarded headers are applied by ForwardedHeadersMiddleware only for trusted proxies.
            return context.Connection.RemoteIpAddress?.ToString();
        }
    }

    public string? UserAgent =>
        _httpContextAccessor.HttpContext?.Request.Headers["User-Agent"].ToString();

    public IReadOnlyList<string> Roles => User?.FindAll(ClaimTypes.Role)
        .Concat(User?.FindAll("role") ?? Enumerable.Empty<Claim>())
        .Select(c => c.Value)
        .Distinct()
        .ToList() ?? [];

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated ?? false;

    public bool IsInRole(string role) => Roles.Contains(role, StringComparer.OrdinalIgnoreCase);

    public Guid? StudentId
    {
        get
        {
            ResolveEntityIds();
            return _cachedStudentId;
        }
    }

    public Guid? FacultyId
    {
        get
        {
            ResolveEntityIds();
            return _cachedFacultyId;
        }
    }

    public Guid? DepartmentId
    {
        get
        {
            ResolveEntityIds();
            return _cachedDeptId;
        }
    }

    private void ResolveEntityIds()
    {
        if (_resolvedIds || !UserId.HasValue) return;

        var customStudentClaim = User?.FindFirst("student_id")?.Value;
        if (Guid.TryParse(customStudentClaim, out var sId))
        {
            _cachedStudentId = sId;
        }
        else
        {
            try
            {
                var dbContext = _serviceProvider.GetService(typeof(ISMSDbContext)) as ISMSDbContext;
                var student = dbContext?.Students.FirstOrDefault(s => s.UserId == UserId.Value);
                _cachedStudentId = student?.Id;
            }
            catch
            {
                // DB offline
            }
        }

        var customFacultyClaim = User?.FindFirst("faculty_id")?.Value;
        if (Guid.TryParse(customFacultyClaim, out var fId))
        {
            _cachedFacultyId = fId;
        }
        else
        {
            try
            {
                var dbContext = _serviceProvider.GetService(typeof(ISMSDbContext)) as ISMSDbContext;
                var faculty = dbContext?.FacultyProfiles.FirstOrDefault(fp => fp.UserId == UserId.Value);
                _cachedFacultyId = faculty?.UserId;
                _cachedDeptId = faculty?.DepartmentId;
            }
            catch
            {
                // DB offline
            }
        }

        var customDeptClaim = User?.FindFirst("dept_id")?.Value;
        if (Guid.TryParse(customDeptClaim, out var dId))
        {
            _cachedDeptId = dId;
        }

        _resolvedIds = true;
    }
}
