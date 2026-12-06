using ApecShield.Domain.Common;
using ApecShield.Domain.Compliance;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class ConsentRecordConfiguration : IEntityTypeConfiguration<ConsentRecord>
{
    public void Configure(EntityTypeBuilder<ConsentRecord> builder)
    {
        builder.ToTable("ConsentRecords");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Language).HasMaxLength(5).IsUnicode(false).IsRequired();
        builder.Property(c => c.IpHash).HasMaxLength(DomainLimits.HashHex).IsUnicode(false);
        builder.HasIndex(c => new { c.UserId, c.Kind, c.PolicyVersion });
        builder.HasOne<AppUser>().WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.NoAction);
    }
}
