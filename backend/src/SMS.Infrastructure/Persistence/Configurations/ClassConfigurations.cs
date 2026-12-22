using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SMS.Domain.Entities.Academics;

namespace SMS.Infrastructure.Persistence.Configurations;

// K-12 phase B: grade subjects, classes, class places and the daily register.

public class GradeSubjectConfiguration : IEntityTypeConfiguration<GradeSubject>
{
    public void Configure(EntityTypeBuilder<GradeSubject> builder)
    {
        builder.ToTable("GradeSubjects");
        builder.HasKey(g => g.Id);
        builder.HasIndex(g => new { g.ProgramId, g.CourseId }).IsUnique();
        builder.HasIndex(g => g.CourseId).IsUnique(); // a subject belongs to one grade
        builder.HasOne(g => g.Grade).WithMany().HasForeignKey(g => g.ProgramId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(g => g.Course).WithMany().HasForeignKey(g => g.CourseId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ClassGroupConfiguration : IEntityTypeConfiguration<ClassGroup>
{
    public void Configure(EntityTypeBuilder<ClassGroup> builder)
    {
        builder.ToTable("ClassGroups");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Name).IsRequired().HasMaxLength(6);
        builder.Property(c => c.SectionCode).IsRequired().HasMaxLength(10);
        builder.Property(c => c.RoomNumber).HasMaxLength(50);
        builder.HasIndex(c => new { c.AcademicCalendarYearId, c.ProgramId, c.Name }).IsUnique();
        builder.HasIndex(c => c.HomeroomTeacherUserId);
        builder.HasOne(c => c.Year).WithMany().HasForeignKey(c => c.AcademicCalendarYearId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.Grade).WithMany().HasForeignKey(c => c.ProgramId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.HomeroomTeacher).WithMany().HasForeignKey(c => c.HomeroomTeacherUserId).OnDelete(DeleteBehavior.SetNull);
        builder.HasMany(c => c.Members).WithOne(m => m.ClassGroup).HasForeignKey(m => m.ClassGroupId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ClassGroupMemberConfiguration : IEntityTypeConfiguration<ClassGroupMember>
{
    public void Configure(EntityTypeBuilder<ClassGroupMember> builder)
    {
        builder.ToTable("ClassGroupMembers");
        builder.HasKey(m => m.Id);
        builder.Ignore(m => m.IsActive);
        builder.Property(m => m.LeaveReason).HasMaxLength(200);
        // A pupil has at most one current class per school year.
        builder.HasIndex(m => new { m.StudentId, m.AcademicCalendarYearId }).IsUnique().HasFilter("\"LeftOn\" IS NULL");
        builder.HasIndex(m => new { m.ClassGroupId, m.StudentId });
        builder.HasOne(m => m.Student).WithMany().HasForeignKey(m => m.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AcademicCalendarYear>().WithMany().HasForeignKey(m => m.AcademicCalendarYearId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class DailyAttendanceRecordConfiguration : IEntityTypeConfiguration<DailyAttendanceRecord>
{
    public void Configure(EntityTypeBuilder<DailyAttendanceRecord> builder)
    {
        builder.ToTable("DailyAttendanceRecords");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Note).HasMaxLength(500);
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
        // One register mark per pupil per day; re-marking updates it.
        builder.HasIndex(a => new { a.StudentId, a.Date }).IsUnique();
        builder.HasIndex(a => new { a.ClassGroupId, a.Date });
        builder.HasOne<ClassGroup>().WithMany().HasForeignKey(a => a.ClassGroupId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SMS.Domain.Entities.Students.Student>().WithMany().HasForeignKey(a => a.StudentId).OnDelete(DeleteBehavior.Restrict);
    }
}
