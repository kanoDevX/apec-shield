using ApecShield.Domain.Common;
using ApecShield.Domain.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public const string DueIndex = "IX_OutboxMessages_Due";

    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("OutboxMessages");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Type).HasMaxLength(DomainLimits.EventType).IsUnicode(false).IsRequired();
        builder.Property(m => m.PayloadJson).HasMaxLength(DomainLimits.OutboxPayload).IsRequired();
        builder.Property(m => m.TraceParent).HasMaxLength(DomainLimits.TraceParent).IsUnicode(false);
        builder.Property(m => m.LastError).HasMaxLength(DomainLimits.OutboxError);
        builder.Ignore(m => m.IsPending);
        builder.HasIndex(m => m.NextAttemptAt).HasDatabaseName(DueIndex)
            .HasFilter("[ProcessedAt] IS NULL AND [DeadLetteredAt] IS NULL");
        builder.HasIndex(m => m.ProcessedAt);
        builder.HasIndex(m => m.DeadLetteredAt);
    }
}
