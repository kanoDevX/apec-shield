using ApecShield.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class UserRoleConfiguration : IEntityTypeConfiguration<IdentityUserRole<Guid>>
{
    public const string SingleAdminIndex = "UX_UserRoles_SingleAdmin";

    public void Configure(EntityTypeBuilder<IdentityUserRole<Guid>> builder)
    {
        // At most one user can ever hold the Admin role (spec §3): enforced by the database itself.
        builder.HasIndex(r => r.RoleId)
            .HasDatabaseName(SingleAdminIndex)
            .IsUnique()
            .HasFilter($"[RoleId] = '{RoleSeed.AdminId}'");
    }
}
