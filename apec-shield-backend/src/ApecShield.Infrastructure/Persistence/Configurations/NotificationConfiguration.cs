using ApecShield.Domain.Common;
using ApecShield.Domain.Notifications;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    /// <summary>One notification per outbox message and user: a message dispatched twice is stored once.</summary>
    public const string SourceIndex = "UX_Notifications_Source_User";

    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).ValueGeneratedNever();
        builder.Property(n => n.Type).HasMaxLength(DomainLimits.EventType).IsUnicode(false).IsRequired();
        builder.Property(n => n.PayloadJson).HasMaxLength(DomainLimits.SmallJson).IsRequired();
        builder.HasIndex(n => new { n.SourceMessageId, n.UserId }).IsUnique().HasDatabaseName(SourceIndex);
        builder.HasIndex(n => new { n.UserId, n.CreatedAt });
        builder.HasIndex(n => n.UserId).HasFilter("[ReadAt] IS NULL").HasDatabaseName("IX_Notifications_Unread");
        builder.HasIndex(n => n.CreatedAt);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(n => n.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}
