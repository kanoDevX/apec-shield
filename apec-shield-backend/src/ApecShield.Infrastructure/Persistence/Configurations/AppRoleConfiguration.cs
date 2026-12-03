using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class AppRoleConfiguration : IEntityTypeConfiguration<AppRole>
{
    public void Configure(EntityTypeBuilder<AppRole> builder)
    {
        builder.Property(r => r.Name).HasMaxLength(32);
        builder.Property(r => r.NormalizedName).HasMaxLength(32);

        // Roles only. No user is ever seeded with a password: the Admin comes from the bootstrap flow.
        builder.HasData(RoleSeed.All());
    }
}
