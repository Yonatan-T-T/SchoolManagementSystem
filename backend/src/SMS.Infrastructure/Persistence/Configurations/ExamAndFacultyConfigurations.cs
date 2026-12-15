using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SMS.Domain.Entities.Coursework;
using SMS.Domain.Entities.Exams;
using SMS.Domain.Entities.Faculty;
using SMS.Domain.Entities.Security;

namespace SMS.Infrastructure.Persistence.Configurations;

public class ExamConfiguration : IEntityTypeConfiguration<Exam>
{
    public void Configure(EntityTypeBuilder<Exam> builder)
    {
        builder.ToTable("Exams");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Title).IsRequired().HasMaxLength(200);
        builder.Property(e => e.TotalMarks).HasPrecision(5, 2);
        builder.Property(e => e.PassMarks).HasPrecision(5, 2);

        builder.HasIndex(e => e.CourseSectionId);
        builder.HasIndex(e => e.IsPublished);

        builder.HasOne(e => e.CourseSection)
            .WithMany()
            .HasForeignKey(e => e.CourseSectionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ExamSittingConfiguration : IEntityTypeConfiguration<ExamSitting>
{
    public void Configure(EntityTypeBuilder<ExamSitting> builder)
    {
        builder.ToTable("ExamSittings");
        builder.HasKey(es => es.Id);

        builder.HasIndex(es => new { es.ExamId, es.StudentId }).IsUnique();
        builder.HasIndex(es => es.ServerDeadlineUtc);
        builder.HasIndex(es => es.Status);

        builder.Property(es => es.TotalScoreEarned).HasPrecision(5, 2);
        builder.Property(es => es.RowVersion).IsConcurrencyToken().ValueGeneratedNever();

        builder.HasOne(es => es.Exam)
            .WithMany(e => e.Sittings)
            .HasForeignKey(es => es.ExamId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(es => es.Student)
            .WithMany()
            .HasForeignKey(es => es.StudentId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ExamQuestionConfiguration : IEntityTypeConfiguration<ExamQuestion>
{
    public void Configure(EntityTypeBuilder<ExamQuestion> builder)
    {
        builder.ToTable("ExamQuestions");
        builder.HasKey(eq => eq.Id);

        builder.Property(eq => eq.Points).HasPrecision(5, 2);
        builder.HasIndex(eq => eq.ExamId);

        builder.HasOne(eq => eq.Exam)
            .WithMany(e => e.Questions)
            .HasForeignKey(eq => eq.ExamId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ExamQuestionOptionConfiguration : IEntityTypeConfiguration<ExamQuestionOption>
{
    public void Configure(EntityTypeBuilder<ExamQuestionOption> builder)
    {
        builder.ToTable("ExamQuestionOptions");
        builder.HasKey(opt => opt.Id);

        builder.HasIndex(opt => opt.QuestionId);

        builder.HasOne(opt => opt.Question)
            .WithMany(q => q.Options)
            .HasForeignKey(opt => opt.QuestionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ExamAnswerConfiguration : IEntityTypeConfiguration<ExamAnswer>
{
    public void Configure(EntityTypeBuilder<ExamAnswer> builder)
    {
        builder.ToTable("ExamAnswers");
        builder.HasKey(ea => ea.Id);

        builder.Property(ea => ea.PointsAwarded).HasPrecision(5, 2);
        builder.Property(ea => ea.Comments).HasMaxLength(500);

        builder.HasIndex(ea => new { ea.ExamSittingId, ea.QuestionId }).IsUnique();

        builder.HasOne(ea => ea.ExamSitting)
            .WithMany(es => es.Answers)
            .HasForeignKey(ea => ea.ExamSittingId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(ea => ea.Question)
            .WithMany()
            .HasForeignKey(ea => ea.QuestionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(ea => ea.SelectedOption)
            .WithMany()
            .HasForeignKey(ea => ea.SelectedOptionId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(ea => ea.GradedByUser)
            .WithMany()
            .HasForeignKey(ea => ea.GradedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class FacultyProfileConfiguration : IEntityTypeConfiguration<FacultyProfile>
{
    public void Configure(EntityTypeBuilder<FacultyProfile> builder)
    {
        builder.ToTable("FacultyProfiles");
        builder.HasKey(fp => fp.Id);

        builder.HasIndex(fp => fp.UserId).IsUnique();
        builder.HasIndex(fp => fp.DepartmentId);

        builder.Property(fp => fp.Title).IsRequired().HasMaxLength(100);
        builder.Property(fp => fp.OfficeLocation).HasMaxLength(100);

        builder.HasOne(fp => fp.User)
            .WithOne()
            .HasForeignKey<FacultyProfile>(fp => fp.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(fp => fp.Department)
            .WithMany()
            .HasForeignKey(fp => fp.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class FacultyLeaveRequestConfiguration : IEntityTypeConfiguration<FacultyLeaveRequest>
{
    public void Configure(EntityTypeBuilder<FacultyLeaveRequest> builder)
    {
        builder.ToTable("FacultyLeaveRequests");
        builder.HasKey(lr => lr.Id);

        builder.HasIndex(lr => lr.FacultyUserId);
        builder.HasIndex(lr => lr.DepartmentId);
        builder.HasIndex(lr => lr.Status);

        builder.Property(lr => lr.Reason).IsRequired().HasMaxLength(500);
        builder.Property(lr => lr.ChairDecisionNotes).HasMaxLength(256);
        builder.Property(lr => lr.DeanDecisionNotes).HasMaxLength(256);

        builder.HasOne(lr => lr.FacultyUser)
            .WithMany()
            .HasForeignKey(lr => lr.FacultyUserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(lr => lr.Department)
            .WithMany()
            .HasForeignKey(lr => lr.DepartmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(lr => lr.SubstituteFacultyUser)
            .WithMany()
            .HasForeignKey(lr => lr.SubstituteFacultyUserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(lr => lr.ChairReviewedByUser)
            .WithMany()
            .HasForeignKey(lr => lr.ChairReviewedByUserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(lr => lr.DeanReviewedByUser)
            .WithMany()
            .HasForeignKey(lr => lr.DeanReviewedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(al => al.Id);

        builder.Property(al => al.Action).IsRequired().HasMaxLength(50);
        builder.Property(al => al.EntityName).IsRequired().HasMaxLength(100);
        builder.Property(al => al.EntityId).IsRequired().HasMaxLength(100);
        builder.Property(al => al.UserEmail).HasMaxLength(256);
        builder.Property(al => al.Role).HasMaxLength(50);
        builder.Property(al => al.IpAddress).HasMaxLength(45);
        builder.Property(al => al.UserAgent).HasMaxLength(256);

        builder.HasIndex(al => al.EntityName);
        builder.HasIndex(al => al.EntityId);
        builder.HasIndex(al => al.UserId);
        builder.HasIndex(al => al.TimestampUtc);
    }
}

public class IdempotencyRecordConfiguration : IEntityTypeConfiguration<IdempotencyRecord>
{
    public void Configure(EntityTypeBuilder<IdempotencyRecord> builder)
    {
        builder.ToTable("IdempotencyRecords");
        builder.HasKey(ir => ir.Id);

        builder.Property(ir => ir.Key).IsRequired().HasMaxLength(128);
        builder.HasIndex(ir => ir.Key).IsUnique();
        builder.Property(ir => ir.Endpoint).IsRequired().HasMaxLength(256);
        builder.Property(ir => ir.RequestHash).IsRequired().HasMaxLength(64);
        builder.HasIndex(ir => ir.ExpiresAtUtc);
    }
}

public class AssignmentConfiguration : IEntityTypeConfiguration<Assignment>
{
    public void Configure(EntityTypeBuilder<Assignment> builder)
    {
        builder.ToTable("Assignments");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.Title).IsRequired().HasMaxLength(200);
        builder.Property(a => a.MaxScore).HasPrecision(5, 2);
        builder.Property(a => a.WeightPercentage).HasPrecision(5, 2);
        builder.HasIndex(a => a.CourseSectionId);

        builder.HasOne(a => a.CourseSection)
            .WithMany()
            .HasForeignKey(a => a.CourseSectionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class AssignmentSubmissionConfiguration : IEntityTypeConfiguration<AssignmentSubmission>
{
    public void Configure(EntityTypeBuilder<AssignmentSubmission> builder)
    {
        builder.ToTable("AssignmentSubmissions");
        builder.HasKey(sub => sub.Id);

        builder.Property(sub => sub.Score).HasPrecision(5, 2);
        builder.Property(sub => sub.FileAttachmentUrl).IsRequired().HasMaxLength(512);
        builder.Property(sub => sub.StoredFileName).IsRequired().HasMaxLength(256);
        builder.Property(sub => sub.OriginalFileName).IsRequired().HasMaxLength(256);
        builder.Property(sub => sub.StudentComments).HasMaxLength(500);

        builder.HasIndex(sub => new { sub.AssignmentId, sub.StudentId }).IsUnique();

        builder.HasOne(sub => sub.Assignment)
            .WithMany(a => a.Submissions)
            .HasForeignKey(sub => sub.AssignmentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(sub => sub.Student)
            .WithMany()
            .HasForeignKey(sub => sub.StudentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(sub => sub.GradedByUser)
            .WithMany()
            .HasForeignKey(sub => sub.GradedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
