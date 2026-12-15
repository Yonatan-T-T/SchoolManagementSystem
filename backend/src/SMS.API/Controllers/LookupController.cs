using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SMS.Application.Features.RegistrarPortal.DTOs;
using SMS.Application.Features.RegistrarPortal.Queries;

namespace SMS.API.Controllers;

/// <summary>Minimal student/semester lookups for desks that must pick a student or term but may not see registrar records.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "StaffLookup")]
public class LookupController : ControllerBase
{
    private const int MaxResults = 25;
    private readonly IMediator _mediator;

    private readonly SMS.Application.Common.Interfaces.ISMSDbContext _db;
    public LookupController(IMediator mediator, SMS.Application.Common.Interfaces.ISMSDbContext db) { _mediator = mediator; _db = db; }

    [HttpGet("programs")]
    public async Task<ActionResult<List<ProgramLookupDto>>> Programs() =>
        Ok(await _db.Programs.AsNoTracking().OrderBy(p => p.Name).Select(p => new ProgramLookupDto(p.Id, p.Code, p.Name)).ToListAsync());

    /// <summary>Search by name, student number or email. Needs at least 2 characters and returns identity fields only (no grades, standing or contact data).</summary>
    [HttpGet("students")]
    public async Task<ActionResult<List<StudentLookupDto>>> SearchStudents([FromQuery] string? search)
    {
        if (string.IsNullOrWhiteSpace(search) || search.Trim().Length < 2)
            return Ok(new List<StudentLookupDto>());

        var rows = await _mediator.Send(new GetAllStudentsQuery(search.Trim(), null, null));
        return Ok(rows.Take(MaxResults)
            .Select(s => new StudentLookupDto(s.StudentId, s.StudentIdNumber, s.FullName, s.ProgramName))
            .ToList());
    }

    [HttpGet("semesters")]
    public async Task<ActionResult<List<SemesterDetailDto>>> GetSemesters()
        => Ok(await _mediator.Send(new GetActiveSemestersQuery()));
}

public record StudentLookupDto(Guid StudentId, string StudentIdNumber, string FullName, string ProgramName);

public record ProgramLookupDto(Guid Id, string Code, string Name);
