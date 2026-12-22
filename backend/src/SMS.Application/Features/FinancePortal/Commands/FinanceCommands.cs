using SMS.Application.Common.Institution;
using MediatR;
using SMS.Application.Features.FinancePortal.DTOs;
using SMS.Domain.Entities.Finance;
using SMS.Domain.Enums;

namespace SMS.Application.Features.FinancePortal.Commands;

[RequiresFeature(InstitutionFeature.PerCreditBilling)]
public record ConfigureFeeStructureCommand(
    Guid ProgramId,
    Guid AcademicCalendarYearId,
    decimal PerCreditRate,
    decimal RegistrationFee,
    decimal LabFeeRate,
    decimal LatePenaltyPercentage,
    string Currency = SMS.Domain.ValueObjects.Money.DefaultCurrency) : IRequest<Guid>;

public record RecordOverTheCounterPaymentCommand(
    Guid CashierUserId,
    Guid StudentId,
    decimal Amount,
    string Currency,
    PaymentMethod PaymentMethod,
    string? TransactionReference,
    string? IdempotencyKey = null) : IRequest<CashierPaymentReceiptDto>;

public record VerifyBankDepositSlipCommand(
    Guid CashierUserId,
    Guid PaymentId,
    bool Approved,
    string? RejectionReason = null) : IRequest<bool>;

[RequiresFeature(InstitutionFeature.PerCreditBilling)]
public record GenerateSemesterInvoicesCommand(
    Guid SemesterId,
    Guid GeneratedByUserId) : IRequest<int>;

public record ApplyFeeWaiverCommand(
    Guid DirectorUserId,
    Guid StudentId,
    Guid SemesterId,
    decimal Amount,
    string Currency,
    string Reason,
    string? SupportingDocUrl = null,
    // Optional: the bill the waiver is for (for example one month's bill); it is taken off that bill first.
    Guid? InvoiceId = null) : IRequest<Guid>;

public record ProcessRefundCommand(
    Guid ManagerUserId,
    Guid StudentId,
    decimal Amount,
    string Currency,
    string Reason) : IRequest<Guid>;

public record EvaluateFinancialHoldsCommand(
    decimal ThresholdAmount = 100.00m,
    string Currency = SMS.Domain.ValueObjects.Money.DefaultCurrency) : IRequest<int>;

public record ConfigureInstallmentPlanCommand(
    string Name,
    Guid AcademicCalendarYearId,
    int TotalInstallments,
    decimal DownPaymentPercentage,
    int GracePeriodDays,
    List<InstallmentRuleDto> Rules) : IRequest<Guid>;

public record ConfigureSponsorBillingCommand(
    string SponsorName,
    string ContactEmail,
    SponsorType SponsorType,
    Guid StudentId,
    Guid SemesterId,
    decimal CoveragePercentage,
    decimal MaxCoverageAmount,
    string Currency = SMS.Domain.ValueObjects.Money.DefaultCurrency) : IRequest<Guid>;
