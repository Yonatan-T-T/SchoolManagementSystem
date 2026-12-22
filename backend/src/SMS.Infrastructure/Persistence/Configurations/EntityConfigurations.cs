using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Coursework;
using SMS.Domain.Entities.Exams;
using SMS.Domain.Entities.Faculty;
using SMS.Domain.Entities.Finance;
using SMS.Domain.Entities.Security;
using SMS.Domain.Entities.Students;
using SMS.Domain.Enums;

namespace SMS.Infrastructure.Persistence.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.HasKey(u => u.Id);

        builder.Property(u => u.Email).HasMaxLength(256);
        builder.HasIndex(u => u.Email).IsUnique().HasFilter("\"Email\" IS NOT NULL");
        builder.Property(u => u.Username).HasMaxLength(64);
        builder.HasIndex(u => u.Username).IsUnique().HasFilter("\"Username\" IS NOT NULL");

        builder.Property(u => u.FirstName).IsRequired().HasMaxLength(100);
        builder.Property(u => u.LastName).IsRequired().HasMaxLength(100);
        builder.Property(u => u.PhoneNumber).HasMaxLength(32);
        builder.Property(u => u.NationalId).HasMaxLength(256); // AES-GCM ciphertext (see SMSDbContext)
        builder.Property(u => u.PasswordHash).IsRequired().HasMaxLength(512);
        builder.Property(u => u.MfaSecret).HasMaxLength(256);

        builder.Property(u => u.RowVersion).IsConcurrencyToken().ValueGeneratedNever();
    }
}

public class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("Roles");
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Name).IsRequired().HasMaxLength(50);
        builder.Property(r => r.Description).HasMaxLength(256);
        builder.HasIndex(r => r.RoleType).IsUnique();
    }
}

public class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
{
    public void Configure(EntityTypeBuilder<UserRole> builder)
    {
        builder.ToTable("UserRoles");
        builder.HasKey(ur => new { ur.UserId, ur.RoleId });

        builder.HasOne(ur => ur.User)
            .WithMany(u => u.UserRoles)
            .HasForeignKey(ur => ur.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(ur => ur.Role)
            .WithMany(r => r.UserRoles)
            .HasForeignKey(ur => ur.RoleId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> builder)
    {
        builder.ToTable("RefreshTokens");
        builder.HasKey(rt => rt.Id);

        builder.Property(rt => rt.TokenHash).IsRequired().HasMaxLength(256);
        builder.HasIndex(rt => rt.TokenHash).IsUnique();
        builder.HasIndex(rt => rt.UserId);

        builder.HasOne(rt => rt.User)
            .WithMany(u => u.RefreshTokens)
            .HasForeignKey(rt => rt.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        builder.ToTable("Departments");
        builder.HasKey(d => d.Id);

        builder.Property(d => d.Code).IsRequired().HasMaxLength(20);
        builder.HasIndex(d => d.Code).IsUnique();
        builder.Property(d => d.Name).IsRequired().HasMaxLength(200);

        builder.HasOne(d => d.Dean)
            .WithMany()
            .HasForeignKey(d => d.DeanId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(d => d.Head)
            .WithMany()
            .HasForeignKey(d => d.HeadId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class ProgramConfiguration : IEntityTypeConfiguration<Program>
{
    public void Configure(EntityTypeBuilder<Program> builder)
    {
        builder.ToTable("Programs");
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Code).IsRequired().HasMaxLength(20);
        builder.HasIndex(p => p.Code).IsUnique();
        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.MinimumGraduationGpa).HasPrecision(3, 2);
        builder.Property(p => p.Kind).HasDefaultValue(ProgramKind.Degree).HasSentinel((ProgramKind)0);
        // One program per grade in a K-12 school.
        builder.HasIndex(p => p.GradeOrder).IsUnique().HasFilter("\"GradeOrder\" IS NOT NULL");

        builder.HasOne(p => p.Department)
            .WithMany(d => d.Programs)
            .HasForeignKey(p => p.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class CourseConfiguration : IEntityTypeConfiguration<Course>
{
    public void Configure(EntityTypeBuilder<Course> builder)
    {
        builder.ToTable("Courses");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Code).IsRequired().HasMaxLength(20);
        builder.HasIndex(c => c.Code).IsUnique();
        builder.Property(c => c.Title).IsRequired().HasMaxLength(200);

        builder.HasOne(c => c.Department)
            .WithMany(d => d.Courses)
            .HasForeignKey(c => c.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class CoursePrerequisiteConfiguration : IEntityTypeConfiguration<CoursePrerequisite>
{
    public void Configure(EntityTypeBuilder<CoursePrerequisite> builder)
    {
        builder.ToTable("CoursePrerequisites");
        builder.HasKey(cp => new { cp.CourseId, cp.PrerequisiteCourseId });

        builder.Property(cp => cp.MinimumGrade).HasMaxLength(5);

        builder.HasOne(cp => cp.Course)
            .WithMany(c => c.Prerequisites)
            .HasForeignKey(cp => cp.CourseId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(cp => cp.PrerequisiteCourse)
            .WithMany(c => c.RequiredFor)
            .HasForeignKey(cp => cp.PrerequisiteCourseId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class CourseSectionConfiguration : IEntityTypeConfiguration<CourseSection>
{
    public void Configure(EntityTypeBuilder<CourseSection> builder)
    {
        builder.ToTable("CourseSections");
        builder.HasKey(cs => cs.Id);

        builder.Property(cs => cs.SectionNumber).IsRequired().HasMaxLength(10);
        builder.Property(cs => cs.RoomNumber).HasMaxLength(50);
        builder.Property(cs => cs.RowVersion).IsConcurrencyToken().ValueGeneratedNever();

        builder.HasIndex(cs => new { cs.CourseId, cs.SemesterId, cs.SectionNumber }).IsUnique();
        builder.HasIndex(cs => cs.InstructorId);
        builder.HasIndex(cs => cs.SemesterId);

        builder.HasOne(cs => cs.Course)
            .WithMany(c => c.Sections)
            .HasForeignKey(cs => cs.CourseId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(cs => cs.Semester)
            .WithMany(s => s.Sections)
            .HasForeignKey(cs => cs.SemesterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(cs => cs.Instructor)
            .WithMany()
            .HasForeignKey(cs => cs.InstructorId)
            .OnDelete(DeleteBehavior.SetNull);

        // K-12: the class a subject class is taught to (null for university sections).
        builder.HasOne<SMS.Domain.Entities.Academics.ClassGroup>()
            .WithMany()
            .HasForeignKey(cs => cs.ClassGroupId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(cs => cs.ClassGroupId);
    }
}

public class StudentConfiguration : IEntityTypeConfiguration<Student>
{
    public void Configure(EntityTypeBuilder<Student> builder)
    {
        builder.ToTable("Students");
        builder.HasKey(s => s.Id);

        builder.Property(s => s.StudentIdNumber).IsRequired().HasMaxLength(30);
        builder.HasIndex(s => s.StudentIdNumber).IsUnique();
        builder.HasIndex(s => s.UserId).IsUnique();

        builder.Property(s => s.CurrentGpa).HasPrecision(3, 2);
        builder.Property(s => s.CumulativeGpa).HasPrecision(3, 2);
        builder.Property(s => s.RowVersion).IsConcurrencyToken().ValueGeneratedNever();

        builder.HasOne(s => s.User)
            .WithOne()
            .HasForeignKey<Student>(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(s => s.Program)
            .WithMany()
            .HasForeignKey(s => s.ProgramId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(s => s.CurrentSemester)
            .WithMany()
            .HasForeignKey(s => s.CurrentSemesterId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class EnrollmentConfiguration : IEntityTypeConfiguration<Enrollment>
{
    public void Configure(EntityTypeBuilder<Enrollment> builder)
    {
        builder.ToTable("Enrollments");
        builder.HasKey(e => e.Id);

        builder.HasIndex(e => new { e.StudentId, e.CourseSectionId }).IsUnique();
        builder.HasIndex(e => e.SemesterId);
        builder.HasIndex(e => e.Status);

        builder.Property(e => e.DropReason).HasMaxLength(256);
        builder.Property(e => e.RowVersion).IsConcurrencyToken().ValueGeneratedNever();

        builder.HasOne(e => e.Student)
            .WithMany(s => s.Enrollments)
            .HasForeignKey(e => e.StudentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.CourseSection)
            .WithMany()
            .HasForeignKey(e => e.CourseSectionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Semester)
            .WithMany()
            .HasForeignKey(e => e.SemesterId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class GradeRecordConfiguration : IEntityTypeConfiguration<GradeRecord>
{
    public void Configure(EntityTypeBuilder<GradeRecord> builder)
    {
        builder.ToTable("GradeRecords");
        builder.HasKey(gr => gr.Id);

        builder.HasIndex(gr => gr.EnrollmentId).IsUnique();
        builder.HasIndex(gr => gr.StudentId);
        builder.HasIndex(gr => gr.CourseSectionId);

        builder.Property(gr => gr.ContinuousAssessmentScore).HasPrecision(5, 2);
        builder.Property(gr => gr.ExamScore).HasPrecision(5, 2);
        builder.Property(gr => gr.FinalScore).HasPrecision(5, 2);
        builder.Property(gr => gr.GradePoints).HasPrecision(3, 2);
        builder.Property(gr => gr.FinalLetterGrade).IsRequired().HasMaxLength(5);
        builder.Property(gr => gr.RowVersion).IsConcurrencyToken().ValueGeneratedNever();

        builder.HasOne(gr => gr.Enrollment)
            .WithOne(e => e.GradeRecord)
            .HasForeignKey<GradeRecord>(gr => gr.EnrollmentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(gr => gr.Student)
            .WithMany()
            .HasForeignKey(gr => gr.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(gr => gr.CourseSection)
            .WithMany()
            .HasForeignKey(gr => gr.CourseSectionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class CreditOverloadApprovalConfiguration : IEntityTypeConfiguration<CreditOverloadApproval>
{
    public void Configure(EntityTypeBuilder<CreditOverloadApproval> builder)
    {
        builder.ToTable("CreditOverloadApprovals");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Justification).HasMaxLength(1000);
        builder.HasIndex(a => new { a.StudentId, a.SemesterId }).IsUnique();
        builder.HasOne(a => a.Student).WithMany().HasForeignKey(a => a.StudentId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class PasswordResetTokenConfiguration : IEntityTypeConfiguration<PasswordResetToken>
{
    public void Configure(EntityTypeBuilder<PasswordResetToken> builder)
    {
        builder.ToTable("PasswordResetTokens");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.TokenHash).IsRequired().HasMaxLength(128);
        builder.HasIndex(t => t.TokenHash).IsUnique();
        builder.HasIndex(t => t.UserId);
        builder.HasOne(t => t.User).WithMany().HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Title).IsRequired().HasMaxLength(200);
        builder.Property(n => n.Message).IsRequired().HasMaxLength(1000);
        builder.HasIndex(n => new { n.UserId, n.CreatedAtUtc });
    }
}

public class AttendanceRecordConfiguration : IEntityTypeConfiguration<AttendanceRecord>
{
    public void Configure(EntityTypeBuilder<AttendanceRecord> builder)
    {
        builder.ToTable("AttendanceRecords");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Note).HasMaxLength(500);
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
        // One mark per student per class session; re-marking updates it.
        builder.HasIndex(a => new { a.CourseSectionId, a.StudentId, a.SessionDate }).IsUnique();
        builder.HasIndex(a => new { a.StudentId, a.CourseSectionId });
    }
}

public class ProgramRequiredCourseConfiguration : IEntityTypeConfiguration<SMS.Domain.Entities.Students.ProgramRequiredCourse>
{
    public void Configure(EntityTypeBuilder<SMS.Domain.Entities.Students.ProgramRequiredCourse> builder)
    {
        builder.ToTable("ProgramRequiredCourses");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.ProgramId, x.CourseId }).IsUnique();
    }
}

public class GraduationApplicationConfiguration : IEntityTypeConfiguration<SMS.Domain.Entities.Students.GraduationApplication>
{
    public void Configure(EntityTypeBuilder<SMS.Domain.Entities.Students.GraduationApplication> builder)
    {
        builder.ToTable("GraduationApplications");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.StudentNote).HasMaxLength(1000);
        builder.Property(x => x.DecisionNote).HasMaxLength(1000);
        builder.HasIndex(x => new { x.StudentId, x.Status });
    }
}

public class AdmissionApplicationConfiguration : IEntityTypeConfiguration<AdmissionApplication>
{
    public void Configure(EntityTypeBuilder<AdmissionApplication> builder)
    {
        builder.ToTable("AdmissionApplications");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ReferenceNumber).HasMaxLength(20);
        builder.Property(x => x.FirstName).HasMaxLength(50);
        builder.Property(x => x.LastName).HasMaxLength(50);
        builder.Property(x => x.Email).HasMaxLength(150);
        builder.Property(x => x.PhoneNumber).HasMaxLength(30);
        builder.Property(x => x.PreviousSchool).HasMaxLength(200);
        builder.Property(x => x.PreviousGpa).HasPrecision(4, 2);
        builder.Property(x => x.Statement).HasMaxLength(4000);
        builder.Property(x => x.DecisionNote).HasMaxLength(1000);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(x => x.ReferenceNumber).IsUnique();
        builder.HasIndex(x => x.Email);
    }
}

public class WaitlistEntryConfiguration : IEntityTypeConfiguration<WaitlistEntry>
{
    public void Configure(EntityTypeBuilder<WaitlistEntry> builder)
    {
        builder.ToTable("WaitlistEntries");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(x => new { x.CourseSectionId, x.Status, x.JoinedAtUtc });
        builder.HasIndex(x => new { x.StudentId, x.Status });
    }
}

public class AdvisingNoteConfiguration : IEntityTypeConfiguration<AdvisingNote>
{
    public void Configure(EntityTypeBuilder<AdvisingNote> builder)
    {
        builder.ToTable("AdvisingNotes");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Text).HasMaxLength(2000);
        builder.HasIndex(x => new { x.StudentId, x.CreatedAtUtc });
    }
}

public class TransferCreditConfiguration : IEntityTypeConfiguration<TransferCredit>
{
    public void Configure(EntityTypeBuilder<TransferCredit> builder)
    {
        builder.ToTable("TransferCredits");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Institution).HasMaxLength(200);
        builder.Property(x => x.ExternalCourseCode).HasMaxLength(30);
        builder.Property(x => x.ExternalCourseTitle).HasMaxLength(200);
        builder.Property(x => x.ExternalGrade).HasMaxLength(10);
        builder.Property(x => x.StudentNote).HasMaxLength(1000);
        builder.Property(x => x.DecisionNote).HasMaxLength(1000);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(x => new { x.StudentId, x.Status });
    }
}

public class GuardianLinkConfiguration : IEntityTypeConfiguration<GuardianLink>
{
    public void Configure(EntityTypeBuilder<GuardianLink> builder)
    {
        builder.ToTable("GuardianLinks");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Relationship).HasMaxLength(50);
        builder.HasIndex(x => new { x.GuardianUserId, x.StudentId });
        builder.HasIndex(x => x.StudentId);
    }
}

public class CourseEvaluationConfiguration : IEntityTypeConfiguration<CourseEvaluation>
{
    public void Configure(EntityTypeBuilder<CourseEvaluation> builder)
    {
        builder.ToTable("CourseEvaluations");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.Property(x => x.Comment).HasMaxLength(2000);
        builder.HasIndex(x => x.CourseSectionId);
    }
}

public class EvaluationSubmissionConfiguration : IEntityTypeConfiguration<EvaluationSubmission>
{
    public void Configure(EntityTypeBuilder<EvaluationSubmission> builder)
    {
        builder.ToTable("EvaluationSubmissions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedNever();
        builder.HasIndex(x => x.EnrollmentId).IsUnique();
    }
}

public class IssuedDocumentConfiguration : IEntityTypeConfiguration<IssuedDocument>
{
    public void Configure(EntityTypeBuilder<IssuedDocument> builder)
    {
        builder.ToTable("IssuedDocuments");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).HasMaxLength(40);
        builder.Property(x => x.Type).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.Signature).HasMaxLength(128);
        builder.Property(x => x.RevokedReason).HasMaxLength(500);
        builder.HasIndex(x => x.Code).IsUnique();
        builder.HasIndex(x => new { x.StudentId, x.Type });
    }
}

public class MessageThreadConfiguration : IEntityTypeConfiguration<MessageThread>
{
    public void Configure(EntityTypeBuilder<MessageThread> builder)
    {
        builder.ToTable("MessageThreads");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Subject).HasMaxLength(150);
        builder.HasIndex(x => x.StarterUserId);
        builder.HasIndex(x => x.OtherUserId);
    }
}

public class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        builder.ToTable("Messages");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Body).HasMaxLength(4000);
        builder.HasIndex(x => new { x.ThreadId, x.CreatedAtUtc });
        builder.HasIndex(x => new { x.SenderUserId, x.CreatedAtUtc });
    }
}


public class OnlinePaymentSessionConfiguration : IEntityTypeConfiguration<OnlinePaymentSession>
{
    public void Configure(EntityTypeBuilder<OnlinePaymentSession> builder)
    {
        builder.ToTable("OnlinePaymentSessions");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.TxRef).HasMaxLength(64).IsRequired();
        builder.HasIndex(x => x.TxRef).IsUnique();
        builder.Property(x => x.Provider).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Currency).HasMaxLength(3);
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.PayerPhone).HasMaxLength(20);
        builder.Property(x => x.ProviderReference).HasMaxLength(100);
        builder.Property(x => x.FailureReason).HasMaxLength(300);
        builder.HasIndex(x => new { x.StudentId, x.CreatedAtUtc });
    }
}

public class DisciplinaryIncidentConfiguration : IEntityTypeConfiguration<DisciplinaryIncident>
{
    public void Configure(EntityTypeBuilder<DisciplinaryIncident> builder)
    {
        builder.ToTable("DisciplinaryIncidents");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Category).HasConversion<string>().HasMaxLength(30);
        builder.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Sanction).HasConversion<string>().HasMaxLength(20);
        builder.Property(x => x.Description).HasMaxLength(2000);
        builder.Property(x => x.StudentStatement).HasMaxLength(2000);
        builder.Property(x => x.DecisionNotes).HasMaxLength(2000);
        builder.Property(x => x.AppealGrounds).HasMaxLength(2000);
        builder.Property(x => x.AppealNotes).HasMaxLength(2000);
        builder.HasIndex(x => new { x.StudentId, x.Status });
        builder.HasIndex(x => new { x.Status, x.CreatedAtUtc });
        builder.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Restrict);
    }
}
