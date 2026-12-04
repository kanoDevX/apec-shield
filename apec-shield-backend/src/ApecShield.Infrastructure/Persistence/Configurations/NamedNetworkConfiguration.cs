using ApecShield.Domain.Common;
using ApecShield.Domain.Networks;
using ApecShield.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class NamedNetworkConfiguration : IEntityTypeConfiguration<NamedNetwork>
{
    public void Configure(EntityTypeBuilder<NamedNetwork> builder)
    {
        builder.ToTable("NamedNetworks");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Name).HasMaxLength(DomainLimits.NetworkName).IsRequired();
        builder.HasIndex(n => n.Name).IsUnique();
        builder.Property(n => n.Cidrs)
            .HasColumnName("CidrsJson")
            .HasMaxLength(DomainLimits.SmallJson)
            .IsUnicode(false)
            .HasConversion((ValueConverter)new JsonValueConverter<IReadOnlyList<string>>(), new JsonValueComparer<IReadOnlyList<string>>())
            .IsRequired();
    }
}
