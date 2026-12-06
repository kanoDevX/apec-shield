using ApecShield.Domain.Common;
using ApecShield.Domain.Compliance;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class GuardianConsentConfiguration : IEntityTypeConfiguration<GuardianConsent>
{
    public void Configure(EntityTypeBuilder<GuardianConsent> builder)
    {
        builder.ToTable("GuardianConsents");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.DocumentRef).HasMaxLength(DomainLimits.GuardianDocumentRef);
        builder.Property(c => c.RevokeReason).HasMaxLength(DomainLimits.DataRequestNote);
        builder.HasIndex(c => c.StudentId).IsUnique();
        builder.HasOne<AppUser>().WithMany().HasForeignKey(c => c.StudentId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(c => c.RecordedBy).OnDelete(DeleteBehavior.NoAction);
    }
}
