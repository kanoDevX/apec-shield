using ApecShield.Domain.Ai;
using ApecShield.Domain.Common;
using ApecShield.Domain.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class QualityReportConfiguration : IEntityTypeConfiguration<QualityReport>
{
    public void Configure(EntityTypeBuilder<QualityReport> builder)
    {
        builder.ToTable("QualityReports");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.IssuesJson).HasMaxLength(DomainLimits.AiResultJson).IsRequired();
        builder.Property(r => r.Summary).HasMaxLength(DomainLimits.Description).IsRequired();
        builder.Property(r => r.Language).HasMaxLength(2);
        builder.Property(r => r.ModelUsed).HasMaxLength(DomainLimits.ModelName);
        builder.HasIndex(r => new { r.TestId, r.CreatedAt });
        builder.HasIndex(r => r.SourceJobId);
        builder.HasOne<Test>().WithMany().HasForeignKey(r => r.TestId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AiJob>().WithMany().HasForeignKey(r => r.SourceJobId).OnDelete(DeleteBehavior.NoAction);
    }
}
