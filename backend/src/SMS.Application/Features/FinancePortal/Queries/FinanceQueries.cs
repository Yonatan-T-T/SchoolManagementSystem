using MediatR;
using SMS.Application.Features.FinancePortal.DTOs;

namespace SMS.Application.Features.FinancePortal.Queries;

public record GetFeeStructuresQuery(Guid? ProgramId = null) : IRequest<List<FeeStructureDto>>;

public record GetCashierDailyCollectionQuery(
    DateTime? Date = null,
    Guid? CashierUserId = null) : IRequest<CashierDailySummaryDto>;

public record GetPendingDepositSlipsQuery(SMS.Application.Common.PageRequest? Page = null) : IRequest<SMS.Application.Common.Paged<PendingDepositSlipDto>>;

public record GetAccountsReceivableAgingQuery() : IRequest<AccountsReceivableAgingDto>;

public record GetRevenueVsWaiversReportQuery(Guid? SemesterId = null) : IRequest<RevenueVsWaiversDto>;

public record GetStudentLedgerStatementQuery(Guid StudentId) : IRequest<LedgerStatementDto>;

public record GetInstallmentPlansQuery(Guid? AcademicCalendarYearId = null) : IRequest<List<InstallmentPlanDto>>;

public record GetSponsorBillingsQuery(Guid? StudentId = null, Guid? SemesterId = null) : IRequest<List<SponsorBillingDto>>;

public record GetPaymentReceiptQuery(Guid? PaymentId = null, string? SerialNumber = null) : IRequest<DigitalPaymentReceiptDetailDto>;
