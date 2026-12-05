using ApecShield.Domain.Academic;
using ApecShield.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class AcademicYearConfiguration : IEntityTypeConfiguration<AcademicYear>
{
    public void Configure(EntityTypeBuilder<AcademicYear> builder)
    {
        builder.ToTable("AcademicYears");
        builder.HasKey(y => y.Id);
        builder.Property(y => y.Name).HasMaxLength(DomainLimits.AcademicYearName).IsRequired();
        builder.HasIndex(y => y.Name).IsUnique();
        builder.HasData(new
        {
            Id = AcademicDefaults.AcademicYearId,
            Name = AcademicDefaults.AcademicYearName,
            StartsOn = AcademicDefaults.YearStartsOn,
            EndsOn = AcademicDefaults.YearEndsOn,
            CreatedAt = SeedTime.Value,
        });
    }
}
