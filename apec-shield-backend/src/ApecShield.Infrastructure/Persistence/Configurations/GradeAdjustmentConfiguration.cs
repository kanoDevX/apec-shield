using ApecShield.Domain.Common;
using ApecShield.Domain.Gradebook;
using ApecShield.Domain.Modules;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class GradeAdjustmentConfiguration : IEntityTypeConfiguration<GradeAdjustment>
{
    public void Configure(EntityTypeBuilder<GradeAdjustment> builder)
    {
        builder.ToTable("GradeAdjustments");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.AdjustedPercent).HasPrecision(5, 2);
        builder.Property(a => a.Comment).HasMaxLength(DomainLimits.AdjustmentComment).IsRequired();
        builder.HasOne<Module>().WithMany().HasForeignKey(a => a.ModuleId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(a => a.StudentId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(a => a.AdjustedBy).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(a => new { a.ModuleId, a.StudentId }).IsUnique();
        builder.HasIndex(a => a.StudentId);
    }
}
