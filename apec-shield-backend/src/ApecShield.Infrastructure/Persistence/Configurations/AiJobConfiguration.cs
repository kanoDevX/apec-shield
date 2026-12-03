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
    public void Configure(EntityTypeBuilder<AiJob> builder)
    {
        builder.ToTable("AiJobs");
        builder.HasKey(j => j.Id);
        builder.Ignore(j => j.IsFinal);
        builder.Property(j => j.ErrorCode).HasMaxLength(DomainLimits.ErrorCode).IsUnicode(false);
        builder.Property(j => j.ModelUsed).HasMaxLength(DomainLimits.ModelName);
        builder.HasIndex(j => new { j.RequestedById, j.CreatedAt });
        builder.HasIndex(j => j.Status);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(j => j.RequestedById).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Test>().WithMany().HasForeignKey(j => j.TestId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<StoredFile>().WithMany().HasForeignKey(j => j.InputFileId).OnDelete(DeleteBehavior.NoAction);
    }
}
