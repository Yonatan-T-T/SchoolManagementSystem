using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SMS.Application.Features.FinancePortal.Commands;
using SMS.Application.Features.FinancePortal.DTOs;
using SMS.Application.Features.FinancePortal.Queries;
using SMS.Application.Features.SchoolFees;

namespace SMS.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "FinanceOnly")]
public class FinanceController : SmsControllerBase
{
    private readonly IMediator _mediator;

    public FinanceController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("fee-structures")]
    public async Task<ActionResult<List<FeeStructureDto>>> GetFeeStructures([FromQuery] Guid? programId)
    {
        var result = await _mediator.Send(new GetFeeStructuresQuery(programId));
        return Ok(result);
    }

    [HttpPost("fee-structures")]
    [Authorize(Policy = SMS.Application.Common.Security.Policies.RequireFinanceManager)]
    public async Task<ActionResult<Guid>> ConfigureFeeStructure([FromBody] ConfigureFeeStructureCommand command)
    {
        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpGet("installment-plans")]
    public async Task<ActionResult<List<InstallmentPlanDto>>> GetInstallmentPlans([FromQuery] Guid? academicCalendarYearId)
    {
        var result = await _mediator.Send(new GetInstallmentPlansQuery(academicCalendarYearId));
        return Ok(result);
    }

    [HttpPost("installment-plans")]
    [Authorize(Policy = SMS.Application.Common.Security.Policies.RequireFinanceManager)]
    public async Task<ActionResult<Guid>> ConfigureInstallmentPlan([FromBody] ConfigureInstallmentPlanCommand command)
    {
        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpGet("sponsor-billings")]
    public async Task<ActionResult<List<SponsorBillingDto>>> GetSponsorBillings([FromQuery] Guid? studentId, [FromQuery] Guid? semesterId)
    {
        var result = await _mediator.Send(new GetSponsorBillingsQuery(studentId, semesterId));
        return Ok(result);
    }

    [HttpPost("sponsor-billings")]
    [Authorize(Policy = SMS.Application.Common.Security.Policies.RequireFinanceManager)]
    public async Task<ActionResult<Guid>> ConfigureSponsorBilling([FromBody] ConfigureSponsorBillingCommand command)
    {
        var result = await _mediator.Send(command);
        return Ok(result);
    }

    [HttpPost("invoices/generate-semester")]
    [Authorize(Policy = SMS.Application.Common.Security.Policies.RequireFinanceManager)]
    public async Task<ActionResult<int>> GenerateSemesterInvoices([FromBody] GenerateInvoicesRequest request)
    {
        var result = await _mediator.Send(new GenerateSemesterInvoicesCommand(request.SemesterId, ActorId));
        return Ok(result);
    }

    [HttpGet("aging-report")]
    public async Task<ActionResult<AccountsReceivableAgingDto>> GetAgingReport()
    {
        var result = await _mediator.Send(new GetAccountsReceivableAgingQuery());
        return Ok(result);
    }

    [HttpGet("revenue-report")]
    public async Task<ActionResult<RevenueVsWaiversDto>> GetRevenueReport([FromQuery] Guid? semesterId)
    {
        var result = await _mediator.Send(new GetRevenueVsWaiversReportQuery(semesterId));
        return Ok(result);
    }

    [HttpGet("students/{studentId:guid}/ledger")]
    public async Task<ActionResult<LedgerStatementDto>> GetStudentLedger(Guid studentId)
    {
        var result = await _mediator.Send(new GetStudentLedgerStatementQuery(studentId));
        return Ok(result);
    }

    [HttpPost("waivers/apply")]
    [Authorize(Policy = SMS.Application.Common.Security.Policies.CanApproveWaivers)]
    public async Task<ActionResult<Guid>> ApplyWaiver([FromBody] ApplyFeeWaiverCommand command)
    {
        var result = await _mediator.Send(command with { DirectorUserId = ActorId });
        return Ok(result);
    }

    [HttpPost("refunds/process")]
    [Authorize(Policy = SMS.Application.Common.Security.Policies.CanReversePayments)]
    public async Task<ActionResult<Guid>> ProcessRefund([FromBody] ProcessRefundCommand command)
    {
        var result = await _mediator.Send(command with { ManagerUserId = ActorId });
        return Ok(result);
    }

    [HttpPost("holds/evaluate")]
    [Authorize(Policy = SMS.Application.Common.Security.Policies.RequireFinanceManager)]
    public async Task<ActionResult<int>> EvaluateFinancialHolds([FromBody] EvaluateFinancialHoldsCommand command)
    {
        var result = await _mediator.Send(command);
        return Ok(result);
    }

    // ---------- K-12 monthly fees (refused in a university) ----------

    [HttpGet("monthly-fees")]
    public async Task<ActionResult<MonthlyFeesDto>> GetMonthlyFees([FromQuery] Guid? academicCalendarYearId) =>
        Ok(await _mediator.Send(new GetMonthlyFeesQuery(academicCalendarYearId)));

    [HttpPost("monthly-fees")]
    [Authorize(Policy = SMS.Application.Common.Security.Policies.RequireFinanceManager)]
    public async Task<ActionResult<Guid>> SetMonthlyFee([FromBody] SetMonthlyFeeCommand command) =>
        Ok(await _mediator.Send(command));

    [HttpGet("monthly-bills")]
    public async Task<ActionResult<List<MonthBillDto>>> GetMonthBills([FromQuery] Guid academicCalendarYearId, [FromQuery] DateOnly month) =>
        Ok(await _mediator.Send(new GetMonthBillsQuery(academicCalendarYearId, month)));

    [HttpPost("monthly-bills/generate")]
    [Authorize(Policy = SMS.Application.Common.Security.Policies.RequireFinanceManager)]
    public async Task<ActionResult<MonthlyBillingResultDto>> GenerateMonthlyBills([FromBody] GenerateMonthlyBillsRequest request) =>
        Ok(await _mediator.Send(new GenerateMonthlyBillsCommand(request.AcademicCalendarYearId, request.Month, request.DueDate, ActorId)));

    [HttpPost("monthly-bills/late-fees")]
    [Authorize(Policy = SMS.Application.Common.Security.Policies.RequireFinanceManager)]
    public async Task<ActionResult<LateFeesResultDto>> ApplyLateFees() =>
        Ok(await _mediator.Send(new ApplyLateFeesCommand(ActorId)));
}

public record GenerateInvoicesRequest(Guid SemesterId);
public record GenerateMonthlyBillsRequest(Guid AcademicCalendarYearId, DateOnly Month, DateOnly? DueDate);
