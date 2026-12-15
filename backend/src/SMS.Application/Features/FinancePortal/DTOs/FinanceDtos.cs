using SMS.Domain.Entities.Finance;
using SMS.Domain.Enums;

namespace SMS.Application.Features.FinancePortal.DTOs;

public record FeeStructureDto(
    Guid Id,
    Guid ProgramId,
    string ProgramName,
    Guid AcademicCalendarYearId,
    string AcademicYearName,
    decimal PerCreditRate,
    decimal RegistrationFee,
    decimal LabFeeRate,
    decimal LatePenaltyPercentage,
    string Currency);

public record CashierDailySummaryDto(
    DateTime Date,
    decimal TotalCollected,
    int TransactionCount,
    string Currency,
    List<PaymentMethodBreakdownDto> MethodBreakdown,
    List<CashierPaymentReceiptDto> RecentPayments);

public record PaymentMethodBreakdownDto(
    PaymentMethod Method,
    decimal TotalAmount,
    int Count);

public record CashierPaymentReceiptDto(
    Guid PaymentId,
    string SerialNumber,
    string PaymentReference,
    string StudentIdNumber,
    string StudentName,
    decimal Amount,
    string Currency,
    PaymentMethod PaymentMethod,
    PaymentStatus Status,
    DateTime PaymentDateUtc,
    string? CashierName);

public record AccountsReceivableAgingDto(
    decimal TotalOutstanding,
    decimal CurrentBucket_0_30,
    decimal Bucket_31_60,
    decimal Bucket_61_90,
    decimal Bucket_Over_90,
    string Currency,
    List<StudentOutstandingBalanceDto> OverdueStudents);

public record StudentOutstandingBalanceDto(
    Guid StudentId,
    string StudentIdNumber,
    string FullName,
    string ProgramName,
    decimal TotalBalance,
    int DaysOverdue,
    bool HasFinancialHold);

public record RevenueVsWaiversDto(
    decimal TotalBilled,
    decimal TotalCollected,
    decimal TotalWaived,
    decimal OutstandingBalance,
    decimal CollectionRatePercentage,
    string Currency);

public record PendingDepositSlipDto(
    Guid PaymentId,
    Guid StudentId,
    string StudentIdNumber,
    string StudentName,
    decimal Amount,
    string Currency,
    string? BankReferenceNumber,
    string? DepositSlipUrl,
    DateTime UploadedAtUtc);

public record LedgerStatementDto(
    Guid FinancialAccountId,
    string AccountNumber,
    Guid StudentId,
    string StudentIdNumber,
    string StudentName,
    decimal CurrentBalance,
    decimal TotalDebits,
    decimal TotalCredits,
    string Currency,
    List<LedgerEntryItemDto> Entries);

public record LedgerEntryItemDto(
    Guid EntryId,
    string TransactionReference,
    FinancialLedgerEntryType TransactionType,
    decimal DebitAmount,
    decimal CreditAmount,
    decimal RunningBalance,
    string Description,
    DateTime TransactionDateUtc);

public record InstallmentPlanDto(
    Guid Id,
    string Name,
    Guid AcademicCalendarYearId,
    int TotalInstallments,
    decimal DownPaymentPercentage,
    int GracePeriodDays,
    bool IsActive,
    List<InstallmentRuleDto> Rules);

public record InstallmentRuleDto(
    int InstallmentNumber,
    decimal PercentageOfTotal,
    int DueDaysFromSemesterStart);

public record InvoiceInstallmentDto(
    Guid Id,
    Guid StudentInvoiceId,
    int InstallmentNumber,
    DateOnly DueDate,
    decimal AmountDue,
    decimal AmountPaid,
    string Currency,
    InstallmentStatus Status);

public record SponsorBillingDto(
    Guid Id,
    string SponsorName,
    string ContactEmail,
    SponsorType SponsorType,
    Guid StudentId,
    string StudentName,
    Guid SemesterId,
    string SemesterName,
    decimal CoveragePercentage,
    decimal MaxCoverageAmount,
    decimal BilledAmount,
    decimal PaidAmount,
    string Currency,
    bool IsActive);

public record DigitalPaymentReceiptDetailDto(
    Guid PaymentId,
    string SerialNumber,
    string PaymentReference,
    string StudentIdNumber,
    string StudentName,
    string ProgramName,
    decimal Amount,
    string Currency,
    PaymentMethod PaymentMethod,
    PaymentStatus Status,
    DateTime PaymentDateUtc,
    string CashierName,
    string VerificationHash,
    string QrVerificationCode);
