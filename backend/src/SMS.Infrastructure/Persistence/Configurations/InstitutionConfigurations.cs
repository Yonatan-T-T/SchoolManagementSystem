using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SMS.Domain.Entities.Institution;

namespace SMS.Infrastructure.Persistence.Configurations;

public class InstitutionSettingsConfiguration : IEntityTypeConfiguration<InstitutionSettings>
{
    public void Configure(EntityTypeBuilder<InstitutionSettings> builder)
    {
        builder.ToTable("InstitutionSettings");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Mode).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(s => s.SchoolName).HasMaxLength(InstitutionSettings.MaxSchoolNameLength).IsRequired();
        builder.Property(s => s.PromotionPassMark).HasPrecision(5, 2);
    }
}
