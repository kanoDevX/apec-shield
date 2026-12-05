using ApecShield.Domain.Academic;
using ApecShield.Domain.Common;
using ApecShield.Domain.Gradebook;
using ApecShield.Domain.Modules;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class ModuleConfiguration : IEntityTypeConfiguration<Module>
{
    /// <summary>A module code is unique per teacher (including archived modules).</summary>
    public const string UniqueCodeIndex = "UX_Modules_OwnerTeacherId_Code";

    public void Configure(EntityTypeBuilder<Module> builder)
    {
        builder.ToTable("Modules");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.SubjectName).HasMaxLength(DomainLimits.SubjectName).IsRequired();
        builder.Property(m => m.Code).HasMaxLength(DomainLimits.ModuleCode).IsRequired();
        builder.Property(m => m.Description).HasMaxLength(DomainLimits.Description);
        builder.Property(m => m.RowVersion).IsRowVersion();

        builder.HasOne<AppUser>().WithMany().HasForeignKey(m => m.OwnerTeacherId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(m => new { m.OwnerTeacherId, m.IsArchived });
        builder.HasIndex(m => new { m.OwnerTeacherId, m.Code }).IsUnique().HasDatabaseName(UniqueCodeIndex);

        builder.HasOne<Semester>().WithMany().HasForeignKey(m => m.SemesterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<GradingScale>().WithMany().HasForeignKey(m => m.GradingScaleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(m => new { m.SemesterId, m.IsArchived });

        builder.HasMany(m => m.Students).WithOne().HasForeignKey(s => s.ModuleId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(m => m.Students).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasQueryFilter(QueryFilters.SoftDelete, m => !m.IsArchived);
    }
}
