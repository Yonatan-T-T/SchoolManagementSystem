using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Interfaces;
using SMS.Domain.Enums;

namespace SMS.API.Controllers;

/// <summary>
/// Authenticated download of uploaded files. Uploads are never served from a public folder: every read is
/// authorised against who the file belongs to, derived from its storage path.
/// </summary>
[Route("api/files")]
[Authorize]
public class FilesController : SmsControllerBase
{
    private readonly IFileStorageService _storage;
    private readonly ISMSDbContext _db;

    public FilesController(IFileStorageService storage, ISMSDbContext db)
    {
        _storage = storage;
        _db = db;
    }

    [HttpGet("{**path}")]
    public async Task<IActionResult> Download(string path, CancellationToken ct)
    {
        string normalized = path.Replace('\\', '/').Trim('/');
        if (normalized.Contains("..")) return NotFound();

        if (!await IsAllowedAsync(normalized, ct)) return Forbid();

        var stream = _storage.OpenRead(normalized);
        if (stream == null) return NotFound();

        new FileExtensionContentTypeProvider().TryGetContentType(normalized, out var contentType);
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(stream, contentType ?? "application/octet-stream", Path.GetFileName(normalized));
    }

    private async Task<bool> IsAllowedAsync(string path, CancellationToken ct)
    {
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3 || !Guid.TryParse(parts[1], out var ownerId)) return false;
        var u = CurrentUser;
        if (u.IsInRole(nameof(UserRoleType.SuperAdmin))) return true;

        switch (parts[0])
        {
            case "deposit-slips": // owner = student id
                return u.StudentId == ownerId ||
                       u.IsInRole(nameof(UserRoleType.Cashier)) ||
                       u.IsInRole(nameof(UserRoleType.FinanceOfficer)) ||
                       u.IsInRole(nameof(UserRoleType.FinanceDirector));

            case "course-modules": // owner = course section id
                if (u.IsInRole(nameof(UserRoleType.Dean)) || u.IsInRole(nameof(UserRoleType.DepartmentHead)))
                    return true;
                if (u.IsInRole(nameof(UserRoleType.Teacher)) &&
                    await _db.CourseSections.AnyAsync(cs => cs.Id == ownerId && cs.InstructorId == u.UserId, ct))
                    return true;
                return u.StudentId is Guid sid && await _db.Enrollments.AnyAsync(
                    e => e.StudentId == sid && e.CourseSectionId == ownerId && e.Status == EnrollmentStatus.Enrolled, ct);

            case "assignments": // owner = assignment id: the section's instructor, or the student who submitted the file
                if (u.IsInRole(nameof(UserRoleType.Dean)) || u.IsInRole(nameof(UserRoleType.DepartmentHead)))
                    return true;
                if (u.IsInRole(nameof(UserRoleType.Teacher)) &&
                    await _db.Assignments.AnyAsync(a => a.Id == ownerId && a.CourseSection.InstructorId == u.UserId, ct))
                    return true;
                if (u.StudentId is Guid ownStudent)
                {
                    string url = "/storage/uploads/" + path;
                    return await _db.AssignmentSubmissions.AnyAsync(
                        x => x.AssignmentId == ownerId && x.StudentId == ownStudent && x.FileAttachmentUrl == url, ct);
                }
                return false;

            default:
                return false;
        }
    }
}
