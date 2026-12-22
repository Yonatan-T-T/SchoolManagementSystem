using Microsoft.EntityFrameworkCore;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Coursework;
using SMS.Domain.Entities.Exams;
using SMS.Domain.Entities.Faculty;
using SMS.Domain.Entities.Finance;
using SMS.Domain.Entities.Institution;
using SMS.Domain.Entities.Security;
using SMS.Domain.Entities.Students;

namespace SMS.Application.Common.Interfaces;

public interface ISMSDbContext
{
    DbSet<User> Users { get; }
    DbSet<Role> Roles { get; }
    DbSet<UserRole> UserRoles { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<PasswordResetToken> PasswordResetTokens { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<IdempotencyRecord> IdempotencyRecords { get; }
    DbSet<InstitutionSettings> InstitutionSettings { get; }

    DbSet<Department> Departments { get; }
    DbSet<Program> Programs { get; }
    DbSet<AcademicCalendarYear> AcademicCalendarYears { get; }
    DbSet<Semester> Semesters { get; }
    DbSet<Course> Courses { get; }
    DbSet<CoursePrerequisite> CoursePrerequisites { get; }
    DbSet<CourseSection> CourseSections { get; }
    DbSet<AttendanceRecord> AttendanceRecords { get; }
    DbSet<GradeSubject> GradeSubjects { get; }
    DbSet<ClassGroup> ClassGroups { get; }
    DbSet<ClassGroupMember> ClassGroupMembers { get; }
    DbSet<DailyAttendanceRecord> DailyAttendanceRecords { get; }
    DbSet<AssessmentComponent> AssessmentComponents { get; }
    DbSet<AssessmentScore> AssessmentScores { get; }
    DbSet<ResultSheet> ResultSheets { get; }
    DbSet<TermResult> TermResults { get; }
    DbSet<YearResult> YearResults { get; }
    DbSet<SMS.Domain.Entities.Students.MessageThread> MessageThreads { get; }
    DbSet<SMS.Domain.Entities.Students.Message> Messages { get; }
    DbSet<SMS.Domain.Entities.Students.IssuedDocument> IssuedDocuments { get; }
    DbSet<CourseEvaluation> CourseEvaluations { get; }
    DbSet<EvaluationSubmission> EvaluationSubmissions { get; }
    DbSet<SMS.Domain.Entities.Students.GuardianLink> GuardianLinks { get; }
    DbSet<SMS.Domain.Entities.Students.TransferCredit> TransferCredits { get; }
    DbSet<SMS.Domain.Entities.Students.AdvisingNote> AdvisingNotes { get; }
    DbSet<SMS.Domain.Entities.Students.WaitlistEntry> WaitlistEntries { get; }
    DbSet<SMS.Domain.Entities.Students.AdmissionApplication> AdmissionApplications { get; }
    DbSet<SMS.Domain.Entities.Students.ProgramRequiredCourse> ProgramRequiredCourses { get; }
    DbSet<SMS.Domain.Entities.Students.GraduationApplication> GraduationApplications { get; }

    DbSet<Student> Students { get; }
    DbSet<Enrollment> Enrollments { get; }
    DbSet<AcademicHold> AcademicHolds { get; }
    DbSet<CreditOverloadApproval> CreditOverloadApprovals { get; }

    DbSet<CourseModule> CourseModules { get; }
    DbSet<ModuleAttachment> ModuleAttachments { get; }
    DbSet<CourseAnnouncement> CourseAnnouncements { get; }
    DbSet<Assignment> Assignments { get; }
    DbSet<AssignmentSubmission> AssignmentSubmissions { get; }
    DbSet<GradeRecord> GradeRecords { get; }
    DbSet<GradeChangeRequest> GradeChangeRequests { get; }

    DbSet<Exam> Exams { get; }
    DbSet<ExamQuestion> ExamQuestions { get; }
    DbSet<ExamQuestionOption> ExamQuestionOptions { get; }
    DbSet<ExamSitting> ExamSittings { get; }
    DbSet<ExamAnswer> ExamAnswers { get; }

    DbSet<FeeStructure> FeeStructures { get; }
    DbSet<InstallmentPlan> InstallmentPlans { get; }
    DbSet<InstallmentScheduleRule> InstallmentScheduleRules { get; }
    DbSet<InvoiceInstallment> InvoiceInstallments { get; }
    DbSet<SponsorBilling> SponsorBillings { get; }
    DbSet<FinancialAccount> FinancialAccounts { get; }
    DbSet<StudentInvoice> StudentInvoices { get; }
    DbSet<InvoiceLineItem> InvoiceLineItems { get; }
    DbSet<StudentPayment> StudentPayments { get; }
    DbSet<OnlinePaymentSession> OnlinePaymentSessions { get; }
    DbSet<DisciplinaryIncident> DisciplinaryIncidents { get; }
    DbSet<FinancialLedgerEntry> FinancialLedgerEntries { get; }
    DbSet<FinancialHold> FinancialHolds { get; }
    DbSet<FeeWaiverRequest> FeeWaiverRequests { get; }

    DbSet<FacultyProfile> FacultyProfiles { get; }
    DbSet<FacultyLeaveRequest> FacultyLeaveRequests { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
