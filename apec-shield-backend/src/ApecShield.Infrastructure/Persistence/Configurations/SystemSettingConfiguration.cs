using ApecShield.Domain.Common;
using ApecShield.Domain.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class SystemSettingConfiguration : IEntityTypeConfiguration<SystemSetting>
{
    public void Configure(EntityTypeBuilder<SystemSetting> builder)
    {
        builder.ToTable("SystemSettings");
        builder.HasKey(s => s.Key);
        builder.Property(s => s.Key).HasMaxLength(DomainLimits.SettingKey).IsUnicode(false);
        builder.Property(s => s.Value).HasMaxLength(DomainLimits.SettingValue).IsRequired();
    }
}
