using ApecShield.Domain.Groups;
using ApecShield.Domain.Modules;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class ModuleStudentConfiguration : IEntityTypeConfiguration<ModuleStudent>
{
    public void Configure(EntityTypeBuilder<ModuleStudent> builder)
    {
        builder.ToTable("ModuleStudents");
        builder.HasKey(s => new { s.ModuleId, s.StudentId });
        builder.HasIndex(s => new { s.StudentId, s.ModuleId }).IsUnique();

        builder.HasOne<AppUser>().WithMany().HasForeignKey(s => s.StudentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(s => s.AssignedBy).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<StudentGroup>().WithMany().HasForeignKey(s => s.SourceGroupId).OnDelete(DeleteBehavior.SetNull);
    }
}
