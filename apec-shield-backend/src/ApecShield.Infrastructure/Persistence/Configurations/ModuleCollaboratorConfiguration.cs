using ApecShield.Domain.Modules;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class ModuleCollaboratorConfiguration : IEntityTypeConfiguration<ModuleCollaborator>
{
    public void Configure(EntityTypeBuilder<ModuleCollaborator> builder)
    {
        builder.ToTable("ModuleCollaborators");
        builder.HasKey(c => c.Id);
        builder.HasOne<Module>().WithMany().HasForeignKey(c => c.ModuleId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(c => c.TeacherId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(c => c.AddedBy).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(c => new { c.ModuleId, c.TeacherId }).IsUnique();
        builder.HasIndex(c => new { c.TeacherId, c.Role });
    }
}
