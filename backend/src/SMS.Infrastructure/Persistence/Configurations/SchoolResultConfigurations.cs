using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SMS.Domain.Entities.Academics;
using SMS.Domain.Entities.Coursework;
using SMS.Domain.Entities.Students;

namespace SMS.Infrastructure.Persistence.Configurations;

// K-12 phase C: assessments and their marks, result sheets, semester results and year results.

public class AssessmentComponentConfiguration : IEntityTypeConfiguration<AssessmentComponent>
{
    public void Configure(EntityTypeBuilder<AssessmentComponent> builder)
    {
        builder.ToTable("AssessmentComponents");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Name).IsRequired().HasMaxLength(AssessmentComponent.MaxNameLength);
        builder.Property(c => c.MaxScore).HasPrecision(5, 2);
        builder.HasIndex(c => new { c.CourseId, c.SemesterId, c.Name }).IsUnique();
        builder.HasOne<Course>().WithMany().HasForeignKey(c => c.CourseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Semester>().WithMany().HasForeignKey(c => c.SemesterId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AssessmentScoreConfiguration : IEntityTypeConfiguration<AssessmentScore>
{
    public void Configure(EntityTypeBuilder<AssessmentScore> builder)
    {
        builder.ToTable("AssessmentScores");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Score).HasPrecision(5, 2);
        builder.HasIndex(s => new { s.GradeRecordId, s.AssessmentComponentId }).IsUnique();
        builder.HasIndex(s => s.AssessmentComponentId);
        builder.HasOne<GradeRecord>().WithMany().HasForeignKey(s => s.GradeRecordId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AssessmentComponent>().WithMany().HasForeignKey(s => s.AssessmentComponentId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ResultSheetConfiguration : IEntityTypeConfiguration<ResultSheet>
{
    public void Configure(EntityTypeBuilder<ResultSheet> builder)
    {
        builder.ToTable("ResultSheets");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.ReturnNote).HasMaxLength(ResultSheet.MaxNoteLength);
        // One semester sheet per class and semester, and one promotion sheet per class.
        builder.HasIndex(s => new { s.ClassGroupId, s.SemesterId }).IsUnique().HasFilter("\"SemesterId\" IS NOT NULL");
        builder.HasIndex(s => new { s.ClassGroupId, s.Kind }).IsUnique().HasFilter("\"Kind\" = 2");
        builder.HasIndex(s => s.Status);
        builder.HasOne<ClassGroup>().WithMany().HasForeignKey(s => s.ClassGroupId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Semester>().WithMany().HasForeignKey(s => s.SemesterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AcademicCalendarYear>().WithMany().HasForeignKey(s => s.AcademicCalendarYearId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class TermResultConfiguration : IEntityTypeConfiguration<TermResult>
{
    public void Configure(EntityTypeBuilder<TermResult> builder)
    {
        builder.ToTable("TermResults");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Average).HasPrecision(5, 2);
        builder.Property(r => r.Comment).HasMaxLength(TermResult.MaxCommentLength);
        builder.HasIndex(r => new { r.StudentId, r.SemesterId }).IsUnique();
        builder.HasIndex(r => new { r.ClassGroupId, r.SemesterId });
        builder.HasOne<Student>().WithMany().HasForeignKey(r => r.StudentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Semester>().WithMany().HasForeignKey(r => r.SemesterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClassGroup>().WithMany().HasForeignKey(r => r.ClassGroupId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class YearResultConfiguration : IEntityTypeConfiguration<YearResult>
{
    public void Configure(EntityTypeBuilder<YearResult> builder)
    {
        builder.ToTable("YearResults");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Average).HasPrecision(5, 2);
        builder.Property(r => r.Note).HasMaxLength(YearResult.MaxNoteLength);
        builder.HasIndex(r => new { r.StudentId, r.AcademicCalendarYearId }).IsUnique();
        builder.HasIndex(r => r.ClassGroupId);
        builder.HasOne<Student>().WithMany().HasForeignKey(r => r.StudentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AcademicCalendarYear>().WithMany().HasForeignKey(r => r.AcademicCalendarYearId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ClassGroup>().WithMany().HasForeignKey(r => r.ClassGroupId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Program>().WithMany().HasForeignKey(r => r.ProgramId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Program>().WithMany().HasForeignKey(r => r.NextProgramId).OnDelete(DeleteBehavior.Restrict);
    }
}
