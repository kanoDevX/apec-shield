using ApecShield.Domain.Common;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.Property(u => u.FullName).HasMaxLength(DomainLimits.FullName).IsRequired();
        builder.Ignore(u => u.BlockedByGuardianConsent);
        builder.HasIndex(u => new { u.IsMinor, u.GuardianConsentOnFile }).HasFilter("[IsMinor] = 1");
        builder.Property(u => u.PreferredLanguage).HasMaxLength(2);
        builder.Property(u => u.UserName).HasMaxLength(64);
        builder.Property(u => u.NormalizedUserName).HasMaxLength(64);
        builder.Property(u => u.Email).HasMaxLength(254);
        builder.Property(u => u.NormalizedEmail).HasMaxLength(254);
        builder.Property(u => u.PhoneNumber).HasMaxLength(32);
        builder.HasIndex(u => u.FullName);
    }
}
