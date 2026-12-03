using ApecShield.Domain.Common;
using ApecShield.Domain.Files;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class StoredFileConfiguration : IEntityTypeConfiguration<StoredFile>
{
    public void Configure(EntityTypeBuilder<StoredFile> builder)
    {
        builder.ToTable("StoredFiles");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.OriginalFileName).HasMaxLength(DomainLimits.FileName).IsRequired();
        builder.Property(f => f.StoredName).HasMaxLength(100).IsUnicode(false).IsRequired();
        builder.Property(f => f.DetectedContentType).HasMaxLength(DomainLimits.ContentType).IsUnicode(false).IsRequired();
        builder.Property(f => f.Sha256).HasMaxLength(DomainLimits.HashHex).IsUnicode(false).IsRequired();
        builder.HasIndex(f => f.StoredName).IsUnique();
        builder.HasIndex(f => new { f.OwnerId, f.Purpose });
        builder.HasOne<AppUser>().WithMany().HasForeignKey(f => f.OwnerId).OnDelete(DeleteBehavior.NoAction);
    }
}
