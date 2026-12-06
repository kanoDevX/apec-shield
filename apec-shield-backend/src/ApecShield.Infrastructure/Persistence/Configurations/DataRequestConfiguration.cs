using ApecShield.Domain.Common;
using ApecShield.Domain.Compliance;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class DataRequestConfiguration : IEntityTypeConfiguration<DataRequest>
{
    public void Configure(EntityTypeBuilder<DataRequest> builder)
    {
        builder.ToTable("DataRequests");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Note).HasMaxLength(DomainLimits.DataRequestNote);
        builder.Property(r => r.RequestNote).HasMaxLength(DomainLimits.DataRequestNote);
        builder.Property(r => r.DownloadTokenHash).HasMaxLength(DomainLimits.HashHex).IsUnicode(false).IsFixedLength();
        builder.HasIndex(r => r.DownloadTokenHash).IsUnique().HasFilter("[DownloadTokenHash] IS NOT NULL");
        builder.HasIndex(r => new { r.UserId, r.Status });
        builder.HasIndex(r => new { r.Status, r.RequestedAt });
        builder.HasIndex(r => r.DownloadExpiresAt);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.NoAction);
    }
}
