using ApecShield.Domain.Attempts;
using ApecShield.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class ViolationEventConfiguration : IEntityTypeConfiguration<ViolationEvent>
{
    public void Configure(EntityTypeBuilder<ViolationEvent> builder)
    {
        builder.ToTable("ViolationEvents");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.DetailsJson).HasMaxLength(DomainLimits.SmallJson);
        builder.HasIndex(v => new { v.AttemptId, v.ServerTimestamp });
        builder.HasOne<Attempt>().WithMany().HasForeignKey(v => v.AttemptId).OnDelete(DeleteBehavior.Cascade);
    }
}
