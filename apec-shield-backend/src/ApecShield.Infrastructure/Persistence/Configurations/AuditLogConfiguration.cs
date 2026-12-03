using ApecShield.Domain.Common;
using ApecShield.Domain.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        // Append-only: the application login has DENY UPDATE, DELETE (deploy/sql/01_logins_and_roles.sql).
        // No foreign key to users, so audit history survives account deletion.
        builder.ToTable("AuditLogs");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).UseIdentityColumn();
        builder.Property(a => a.Action).HasMaxLength(DomainLimits.AuditAction).IsUnicode(false).IsRequired();
        builder.Property(a => a.EntityType).HasMaxLength(DomainLimits.EntityType).IsUnicode(false).IsRequired();
        builder.Property(a => a.EntityId).HasMaxLength(DomainLimits.EntityId).IsUnicode(false);
        builder.Property(a => a.IpHash).HasMaxLength(DomainLimits.HashHex).IsUnicode(false);
        builder.Property(a => a.DetailsJson).HasMaxLength(DomainLimits.SmallJson);
        builder.HasIndex(a => a.At);
        builder.HasIndex(a => new { a.ActorId, a.At });
    }
}
