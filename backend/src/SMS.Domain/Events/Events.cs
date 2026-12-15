using SMS.Domain.Common;

namespace SMS.Domain.Events;

public record CourseRegisteredEvent(
    Guid StudentId,
    Guid CourseSectionId,
    Guid SemesterId,
    int Credits) : DomainEventBase;

public record CourseDroppedEvent(
    Guid StudentId,
    Guid CourseSectionId,
    Guid SemesterId,
    int Credits) : DomainEventBase;

public record InvoiceIssuedEvent(
    Guid InvoiceId,
    Guid StudentId,
    Guid SemesterId,
    decimal NetAmount) : DomainEventBase;

public record PaymentRecordedEvent(
    Guid PaymentId,
    Guid StudentId,
    decimal Amount,
    string PaymentMethod) : DomainEventBase;

public record PaymentVerifiedEvent(
    Guid PaymentId,
    Guid StudentId,
    decimal Amount) : DomainEventBase;

public record PaymentReversedEvent(
    Guid PaymentId,
    Guid StudentId,
    decimal Amount,
    string Reason) : DomainEventBase;

public record FinancialHoldPlacedEvent(
    Guid StudentId,
    decimal OutstandingBalance,
    decimal ThresholdAmount,
    string Reason) : DomainEventBase;

public record FinancialHoldLiftedEvent(
    Guid StudentId,
    decimal CurrentBalance) : DomainEventBase;

public record GradeSubmittedEvent(
    Guid GradeRecordId,
    Guid CourseSectionId,
    Guid StudentId,
    string LetterGrade) : DomainEventBase;

public record ExamSittingStartedEvent(
    Guid SittingId,
    Guid ExamId,
    Guid StudentId,
    DateTime DeadlineUtc) : DomainEventBase;

public record ExamSittingSubmittedEvent(
    Guid SittingId,
    Guid ExamId,
    Guid StudentId,
    decimal ScoreEarned) : DomainEventBase;
