using ApecShield.Domain.Attempts;
using ApecShield.Domain.Common;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class AccessRestorationConfiguration : IEntityTypeConfiguration<AccessRestoration>
{
    public void Configure(EntityTypeBuilder<AccessRestoration> builder)
    {
        builder.ToTable("AccessRestorations");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Reason).HasMaxLength(DomainLimits.Reason).IsRequired();
        builder.HasIndex(r => r.AttemptId);
        builder.HasOne<Attempt>().WithMany().HasForeignKey(r => r.AttemptId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(r => r.TeacherId).OnDelete(DeleteBehavior.NoAction);
    }
}
