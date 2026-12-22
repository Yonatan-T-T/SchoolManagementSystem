using SMS.Application.Common.Institution;
using MediatR;
using SMS.Application.Features.StudentPortal.DTOs;
using SMS.Domain.Entities.Finance;

namespace SMS.Application.Features.StudentPortal.Queries;

public record GetStudentDashboardQuery(Guid StudentId) : IRequest<StudentDashboardDto>;

[RequiresFeature(InstitutionFeature.CourseRegistration)]
public record GetAvailableCourseSectionsQuery(Guid StudentId, Guid SemesterId) : IRequest<List<CourseRegistrationPreviewDto>>;

public record GetStudentEnrollmentsQuery(Guid StudentId, Guid? SemesterId = null) : IRequest<List<EnrolledSectionSummaryDto>>;

public record GetStudentGradesQuery(Guid StudentId) : IRequest<StudentGradeReportDto>;

[RequiresFeature(InstitutionFeature.Transcript)]
public record GetOfficialTranscriptQuery(Guid StudentId) : IRequest<VerifiableTranscriptDto>;

public record CourseModuleDto(
    Guid ModuleId,
    string Title,
    string? Description,
    int OrderIndex,
    List<ModuleAttachmentDto> Attachments);

public record ModuleAttachmentDto(
    Guid AttachmentId,
    string FileName,
    string FileUrl,
    long FileSizeBytes,
    string FileType);

public record StudentInvoiceDto(
    Guid InvoiceId,
    string InvoiceNumber,
    string SemesterName,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal BalanceRemaining,
    string Currency,
    string Status,
    DateTime DueDateUtc,
    List<InvoiceLineItemDto> Items,
    // K-12 monthly bill: the month it is for, and a label for it ("September 2026"); a university invoice shows the semester.
    DateOnly? BillingMonth = null,
    string? PeriodLabel = null);

public record InvoiceLineItemDto(
    Guid LineItemId,
    string Description,
    decimal Amount,
    string Currency,
    string FeeCategory);

public record StudentPaymentDto(
    Guid PaymentId,
    string ReceiptNumber,
    decimal Amount,
    string Currency,
    string PaymentMethod,
    string Status,
    DateTime PaymentDateUtc,
    string? TransactionReference,
    string? VerificationNotes);

public record GetCourseModulesQuery(Guid StudentId, Guid CourseSectionId) : IRequest<List<CourseModuleDto>>;

public record GetStudentInvoicesQuery(Guid StudentId) : IRequest<List<StudentInvoiceDto>>;

public record GetStudentPaymentsQuery(Guid StudentId) : IRequest<List<StudentPaymentDto>>;

public record GetStudentExamsQuery(Guid StudentId) : IRequest<List<StudentExamListItemDto>>;

public record GetStudentAssignmentsQuery(Guid StudentId) : IRequest<List<StudentAssignmentDto>>;
