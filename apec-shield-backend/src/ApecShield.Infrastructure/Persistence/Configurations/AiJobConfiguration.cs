using ApecShield.Domain.Ai;
using ApecShield.Domain.Common;
using ApecShield.Domain.Files;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class AiJobConfiguration : IEntityTypeConfiguration<AiJob>
{
    /// <summary>Unique filtered index: at most one pending (Queued/Processing) job per type and target.</summary>
    public const string PendingTargetIndex = "UX_AiJobs_PendingTarget";

    public void Configure(EntityTypeBuilder<AiJob> builder)
    {
        builder.ToTable("AiJobs");
        builder.HasKey(j => j.Id);
        builder.Ignore(j => j.IsFinal);

        // Optimistic claim: an UPDATE only succeeds while the status is still the one that was read,
        // so a dispatch and a concurrent callback (or two dispatchers) never overwrite each other.
        builder.Property(j => j.Status).IsConcurrencyToken();
        builder.Property(j => j.Language).HasMaxLength(2);
        builder.Property(j => j.ErrorCode).HasMaxLength(DomainLimits.ErrorCode).IsUnicode(false);
        builder.Property(j => j.ModelUsed).HasMaxLength(DomainLimits.ModelName);
        builder.Property(j => j.ParametersJson).HasMaxLength(DomainLimits.SmallJson);
        builder.Property(j => j.QuotaUnits).HasDefaultValue(1).HasSentinel(0);

        builder.HasIndex(j => new { j.RequestedById, j.CreatedAt });
        builder.HasIndex(j => new { j.Status, j.NextDispatchAt });
        builder.HasIndex(j => new { j.TargetId, j.Type }); // "already analysed?" lookups of the planner
        builder.HasIndex(j => new { j.Type, j.TargetId })
            .HasDatabaseName(PendingTargetIndex)
            .IsUnique()
            .HasFilter($"[TargetId] IS NOT NULL AND [Status] IN ('{nameof(AiJobStatus.Queued)}', '{nameof(AiJobStatus.Processing)}')");

        builder.HasOne<AppUser>().WithMany().HasForeignKey(j => j.RequestedById).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Test>().WithMany().HasForeignKey(j => j.TestId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<StoredFile>().WithMany().HasForeignKey(j => j.InputFileId).OnDelete(DeleteBehavior.NoAction);
    }
}
