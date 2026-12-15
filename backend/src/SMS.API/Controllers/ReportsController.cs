using System.Text;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Interfaces;
using SMS.Application.Features.Reports;

namespace SMS.API.Controllers;

/// <summary>Academic management reports. Each is one table, as JSON or (with ?format=csv) as a download.</summary>
[ApiController]
[Route("api/reports")]
[Authorize(Policy = "ReportsAccess")]
public class ReportsController : ControllerBase
{
    private readonly IMediator _mediator;
    private readonly ISMSDbContext _db;
    public ReportsController(IMediator mediator, ISMSDbContext db) { _mediator = mediator; _db = db; }

    public record ReportSemesterDto(Guid Id, string Name, bool IsCurrent);

    /// <summary>Semester choices for the reports screen (deans and chairs cannot use the registrar endpoints).</summary>
    [HttpGet("semesters")]
    public async Task<ActionResult<List<ReportSemesterDto>>> Semesters() =>
        Ok(await _db.Semesters.AsNoTracking().OrderByDescending(s => s.StartDate).Select(s => new ReportSemesterDto(s.Id, s.Name, s.IsCurrent)).ToListAsync());

    [HttpGet]
    public async Task<ActionResult<List<ReportInfoDto>>> List() => Ok(await _mediator.Send(new ListReportsQuery()));

    [HttpGet("{key}")]
    public async Task<IActionResult> Run(string key, [FromQuery] Guid? semesterId, [FromQuery] string? format)
    {
        var table = await _mediator.Send(new RunReportQuery(key, semesterId));
        if (string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase))
            return File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(Csv.Render(table))).ToArray(), "text/csv; charset=utf-8", $"{table.Key}-{DateTime.UtcNow:yyyyMMdd}.csv");
        return Ok(table);
    }
}
