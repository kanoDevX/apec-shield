using ApecShield.Domain.Ai;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Common;
using ApecShield.Domain.Integrity;
using ApecShield.Domain.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class IntegrityReportConfiguration : IEntityTypeConfiguration<IntegrityReport>
{
    public void Configure(EntityTypeBuilder<IntegrityReport> builder)
    {
        builder.ToTable("IntegrityReports");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.SignalsJson).IsRequired();
        builder.Property(r => r.SummaryText).HasMaxLength(DomainLimits.Description).IsRequired();
        builder.Property(r => r.Language).HasMaxLength(2);
        builder.Property(r => r.ModelUsed).HasMaxLength(DomainLimits.ModelName);
        builder.Property(r => r.TeacherNote).HasMaxLength(DomainLimits.TeacherComment);
        builder.HasIndex(r => new { r.TestId, r.Kind });
        builder.HasIndex(r => r.AttemptId);
        builder.HasIndex(r => r.SourceJobId);
        builder.HasOne<Test>().WithMany().HasForeignKey(r => r.TestId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AiJob>().WithMany().HasForeignKey(r => r.SourceJobId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Attempt>().WithMany().HasForeignKey(r => r.AttemptId).OnDelete(DeleteBehavior.NoAction);
    }
}
