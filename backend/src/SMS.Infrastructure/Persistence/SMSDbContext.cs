using MediatR;
using Microsoft.EntityFrameworkCore;
using SMS.Application.Common.Interfaces;
using SMS.Application.Common.Notifications;
using SMS.Domain.Common;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Coursework;
using SMS.Domain.Entities.Exams;
using SMS.Domain.Entities.Faculty;
using SMS.Domain.Entities.Finance;
using SMS.Domain.Entities.Institution;
using SMS.Domain.Entities.Security;
using SMS.Domain.Entities.Students;
using SMS.Domain.Interfaces;

namespace SMS.Infrastructure.Persistence;

public class SMSDbContext : DbContext, IUnitOfWork, ISMSDbContext
{
    private readonly IMediator? _mediator;
    private readonly ISensitiveDataProtector? _protector;

    public SMSDbContext(DbContextOptions<SMSDbContext> options, IMediator? mediator = null, ISensitiveDataProtector? protector = null)
        : base(options)
    {
        _mediator = mediator;
        _protector = protector;
    }

    /// <summary>True when sensitive columns are encrypted at rest. Part of the EF model cache key (see <see cref="SmsModelCacheKeyFactory"/>).</summary>
    internal bool EncryptsSensitiveColumns => _protector != null;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        // The model differs with and without encryption, so it must be cached separately for each.
        optionsBuilder.ReplaceService<Microsoft.EntityFrameworkCore.Infrastructure.IModelCacheKeyFactory, SmsModelCacheKeyFactory>();
        base.OnConfiguring(optionsBuilder);
    }

    // Security & Auth
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();
    public DbSet<InstitutionSettings> InstitutionSettings => Set<InstitutionSettings>();

    // Academics
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Program> Programs => Set<Program>();
    public DbSet<AcademicCalendarYear> AcademicCalendarYears => Set<AcademicCalendarYear>();
    public DbSet<Semester> Semesters => Set<Semester>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<CoursePrerequisite> CoursePrerequisites => Set<CoursePrerequisite>();
    public DbSet<CourseSection> CourseSections => Set<CourseSection>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
    public DbSet<GradeSubject> GradeSubjects => Set<GradeSubject>();
    public DbSet<ClassGroup> ClassGroups => Set<ClassGroup>();
    public DbSet<ClassGroupMember> ClassGroupMembers => Set<ClassGroupMember>();
    public DbSet<DailyAttendanceRecord> DailyAttendanceRecords => Set<DailyAttendanceRecord>();
    public DbSet<AssessmentComponent> AssessmentComponents => Set<AssessmentComponent>();
    public DbSet<AssessmentScore> AssessmentScores => Set<AssessmentScore>();
    public DbSet<ResultSheet> ResultSheets => Set<ResultSheet>();
    public DbSet<TermResult> TermResults => Set<TermResult>();
    public DbSet<YearResult> YearResults => Set<YearResult>();
    public DbSet<SMS.Domain.Entities.Students.MessageThread> MessageThreads => Set<SMS.Domain.Entities.Students.MessageThread>();
    public DbSet<SMS.Domain.Entities.Students.Message> Messages => Set<SMS.Domain.Entities.Students.Message>();
    public DbSet<SMS.Domain.Entities.Students.IssuedDocument> IssuedDocuments => Set<SMS.Domain.Entities.Students.IssuedDocument>();
    public DbSet<CourseEvaluation> CourseEvaluations => Set<CourseEvaluation>();
    public DbSet<EvaluationSubmission> EvaluationSubmissions => Set<EvaluationSubmission>();
    public DbSet<SMS.Domain.Entities.Students.GuardianLink> GuardianLinks => Set<SMS.Domain.Entities.Students.GuardianLink>();
    public DbSet<SMS.Domain.Entities.Students.TransferCredit> TransferCredits => Set<SMS.Domain.Entities.Students.TransferCredit>();
    public DbSet<SMS.Domain.Entities.Students.AdvisingNote> AdvisingNotes => Set<SMS.Domain.Entities.Students.AdvisingNote>();
    public DbSet<SMS.Domain.Entities.Students.WaitlistEntry> WaitlistEntries => Set<SMS.Domain.Entities.Students.WaitlistEntry>();
    public DbSet<SMS.Domain.Entities.Students.AdmissionApplication> AdmissionApplications => Set<SMS.Domain.Entities.Students.AdmissionApplication>();
    public DbSet<SMS.Domain.Entities.Students.ProgramRequiredCourse> ProgramRequiredCourses => Set<SMS.Domain.Entities.Students.ProgramRequiredCourse>();
    public DbSet<SMS.Domain.Entities.Students.GraduationApplication> GraduationApplications => Set<SMS.Domain.Entities.Students.GraduationApplication>();

    // Students & Registration
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<AcademicHold> AcademicHolds => Set<AcademicHold>();
    public DbSet<CreditOverloadApproval> CreditOverloadApprovals => Set<CreditOverloadApproval>();

    // Coursework & LMS
    public DbSet<CourseModule> CourseModules => Set<CourseModule>();
    public DbSet<ModuleAttachment> ModuleAttachments => Set<ModuleAttachment>();
    public DbSet<CourseAnnouncement> CourseAnnouncements => Set<CourseAnnouncement>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<AssignmentSubmission> AssignmentSubmissions => Set<AssignmentSubmission>();
    public DbSet<GradeRecord> GradeRecords => Set<GradeRecord>();
    public DbSet<GradeChangeRequest> GradeChangeRequests => Set<GradeChangeRequest>();

    // Timed Exams
    public DbSet<Exam> Exams => Set<Exam>();
    public DbSet<ExamQuestion> ExamQuestions => Set<ExamQuestion>();
    public DbSet<ExamQuestionOption> ExamQuestionOptions => Set<ExamQuestionOption>();
    public DbSet<ExamSitting> ExamSittings => Set<ExamSitting>();
    public DbSet<ExamAnswer> ExamAnswers => Set<ExamAnswer>();

    // Finance & Double-Entry Ledger
    public DbSet<FeeStructure> FeeStructures => Set<FeeStructure>();
    public DbSet<InstallmentPlan> InstallmentPlans => Set<InstallmentPlan>();
    public DbSet<InstallmentScheduleRule> InstallmentScheduleRules => Set<InstallmentScheduleRule>();
    public DbSet<InvoiceInstallment> InvoiceInstallments => Set<InvoiceInstallment>();
    public DbSet<SponsorBilling> SponsorBillings => Set<SponsorBilling>();
    public DbSet<FinancialAccount> FinancialAccounts => Set<FinancialAccount>();
    public DbSet<StudentInvoice> StudentInvoices => Set<StudentInvoice>();
    public DbSet<InvoiceLineItem> InvoiceLineItems => Set<InvoiceLineItem>();
    public DbSet<StudentPayment> StudentPayments => Set<StudentPayment>();
    public DbSet<OnlinePaymentSession> OnlinePaymentSessions => Set<OnlinePaymentSession>();
    public DbSet<DisciplinaryIncident> DisciplinaryIncidents => Set<DisciplinaryIncident>();
    public DbSet<FinancialLedgerEntry> FinancialLedgerEntries => Set<FinancialLedgerEntry>();
    public DbSet<FinancialHold> FinancialHolds => Set<FinancialHold>();
    public DbSet<FeeWaiverRequest> FeeWaiverRequests => Set<FeeWaiverRequest>();

    // Faculty & Department Management
    public DbSet<FacultyProfile> FacultyProfiles => Set<FacultyProfile>();
    public DbSet<FacultyLeaveRequest> FacultyLeaveRequests => Set<FacultyLeaveRequest>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SMSDbContext).Assembly);

        // Encrypt sensitive columns at rest (AES-GCM). Rows written before encryption was switched on are still read
        // correctly (Unprotect passes plaintext through) and are encrypted on the next write or by SensitiveColumnBackfill.
        if (_protector != null)
        {
            var encrypted = new Converters.EncryptedConverter(_protector);
            modelBuilder.Entity<User>().Property(u => u.NationalId).HasConversion(encrypted);
            modelBuilder.Entity<User>().Property(u => u.MfaSecret).HasConversion(encrypted);
        }

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            // Ids are assigned client-side (Guid.NewGuid() in BaseEntity). Declaring that explicitly makes EF treat a new
            // child added to an already-tracked parent as Added; otherwise it is marked Modified and UPDATEs 0 rows.
            if (typeof(BaseEntity).IsAssignableFrom(entityType.ClrType) && entityType.BaseType == null)
            {
                modelBuilder.Entity(entityType.ClrType).Property(nameof(BaseEntity.Id)).ValueGeneratedNever();
            }

            if (typeof(IConcurrencyAware).IsAssignableFrom(entityType.ClrType))
            {
                modelBuilder.Entity(entityType.ClrType)
                    .Property<byte[]>(nameof(IConcurrencyAware.RowVersion))
                    .IsConcurrencyToken()
                    .ValueGeneratedNever();
            }
        }
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        // Manage optimistic concurrency tokens for PostgreSQL
        foreach (var entry in ChangeTracker.Entries<IConcurrencyAware>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                entry.Entity.RowVersion = Guid.NewGuid().ToByteArray();
            }
        }

        // Extract domain events before saving
        var entitiesWithEvents = ChangeTracker.Entries<IHasDomainEvents>()
            .Select(e => e.Entity)
            .Where(e => e.DomainEvents.Any())
            .ToList();

        var domainEvents = entitiesWithEvents
            .SelectMany(e => e.DomainEvents)
            .ToList();

        // Clear events so they don't fire twice
        foreach (var entity in entitiesWithEvents)
        {
            entity.ClearDomainEvents();
        }

        // The save and every domain-event handler it triggers form ONE unit of work: if a handler
        // (e.g. billing) fails, the originating change is rolled back too. Nested SaveChanges calls made by
        // handlers join this transaction.
        bool ownsTransaction = Database.CurrentTransaction == null && Database.IsRelational();
        var transaction = ownsTransaction ? await Database.BeginTransactionAsync(cancellationToken) : null;

        try
        {
            var result = await base.SaveChangesAsync(cancellationToken);

            if (_mediator != null)
            {
                foreach (var domainEvent in domainEvents)
                {
                    var notificationType = typeof(DomainEventNotification<>).MakeGenericType(domainEvent.GetType());
                    var notification = (INotification)Activator.CreateInstance(notificationType, domainEvent)!;
                    await _mediator.Publish(notification, cancellationToken);
                }
            }

            if (transaction != null)
                await transaction.CommitAsync(cancellationToken);

            return result;
        }
        finally
        {
            if (transaction != null)
                await transaction.DisposeAsync();
        }
    }

    public async Task BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (Database.CurrentTransaction == null)
        {
            await Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, cancellationToken);
        }
    }

    public async Task CommitTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (Database.CurrentTransaction != null)
        {
            await Database.CommitTransactionAsync(cancellationToken);
        }
    }

    public async Task RollbackTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (Database.CurrentTransaction != null)
        {
            await Database.RollbackTransactionAsync(cancellationToken);
        }
    }
}

/// <summary>Caches the EF model separately for contexts with and without column encryption.</summary>
internal sealed class SmsModelCacheKeyFactory : Microsoft.EntityFrameworkCore.Infrastructure.IModelCacheKeyFactory
{
    public object Create(DbContext context, bool designTime) =>
        context is SMSDbContext sms
            ? (context.GetType(), sms.EncryptsSensitiveColumns, designTime)
            : (object)(context.GetType(), designTime);
}
