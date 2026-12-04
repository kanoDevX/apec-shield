using ApecShield.Domain.Networks;
using ApecShield.Domain.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class TestAllowedNetworkConfiguration : IEntityTypeConfiguration<TestAllowedNetwork>
{
    public void Configure(EntityTypeBuilder<TestAllowedNetwork> builder)
    {
        builder.ToTable("TestAllowedNetworks");
        builder.HasKey(n => new { n.TestId, n.NetworkId });

        // A network in use by a test cannot be deleted (NETWORK_IN_USE).
        builder.HasOne<NamedNetwork>().WithMany().HasForeignKey(n => n.NetworkId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(n => n.NetworkId);
    }
}
