using ApecShield.Domain.Academic;
using ApecShield.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class SemesterConfiguration : IEntityTypeConfiguration<Semester>
{
    public void Configure(EntityTypeBuilder<Semester> builder)
    {
        builder.ToTable("Semesters");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Name).HasMaxLength(DomainLimits.SemesterName).IsRequired();
        builder.HasOne<AcademicYear>().WithMany().HasForeignKey(s => s.AcademicYearId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(s => new { s.AcademicYearId, s.Name }).IsUnique();
        builder.HasIndex(s => new { s.StartsOn, s.EndsOn });
        builder.HasData(new
        {
            Id = AcademicDefaults.SemesterId,
            AcademicYearId = AcademicDefaults.AcademicYearId,
            Term = SemesterTerm.Autumn,
            Name = AcademicDefaults.SemesterName,
            StartsOn = AcademicDefaults.YearStartsOn,
            EndsOn = AcademicDefaults.SemesterEndsOn,
            IsArchived = false,
            CreatedAt = SeedTime.Value,
        });
    }
}
