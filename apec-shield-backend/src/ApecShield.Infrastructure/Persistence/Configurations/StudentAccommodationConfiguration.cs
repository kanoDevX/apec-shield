using ApecShield.Domain.Accommodations;
using ApecShield.Domain.Common;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class StudentAccommodationConfiguration : IEntityTypeConfiguration<StudentAccommodation>
{
    public void Configure(EntityTypeBuilder<StudentAccommodation> builder)
    {
        builder.ToTable("StudentAccommodations");
        builder.HasKey(a => a.StudentId);
        builder.Property(a => a.TimeMultiplier).HasPrecision(3, 2);
        builder.Property(a => a.Note).HasMaxLength(DomainLimits.AccommodationNote);

        builder.HasOne<AppUser>().WithMany().HasForeignKey(a => a.StudentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(a => a.UpdatedBy).OnDelete(DeleteBehavior.NoAction);
    }
}
