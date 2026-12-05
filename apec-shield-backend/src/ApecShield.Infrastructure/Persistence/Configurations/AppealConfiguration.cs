using ApecShield.Domain.Appeals;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Common;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class AppealConfiguration : IEntityTypeConfiguration<Appeal>
{
    /// <summary>At most one open appeal per question of an attempt (F13).</summary>
    public const string OneOpenIndex = "UX_Appeals_AttemptId_QuestionId_Open";

    public void Configure(EntityTypeBuilder<Appeal> builder)
    {
        builder.ToTable("Appeals");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Text).HasMaxLength(DomainLimits.AppealText).IsRequired();
        builder.Property(a => a.Reply).HasMaxLength(DomainLimits.AppealText);
        builder.Property(a => a.RowVersion).IsRowVersion();
        builder.HasOne<Attempt>().WithMany().HasForeignKey(a => a.AttemptId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Test>().WithMany().HasForeignKey(a => a.TestId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(a => a.StudentId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(a => a.ResolvedBy).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(a => new { a.AttemptId, a.QuestionId }).IsUnique().HasFilter("[Status] = 'Open'").HasDatabaseName(OneOpenIndex);
        builder.HasIndex(a => new { a.TestId, a.Status });
        builder.HasIndex(a => a.StudentId);
    }
}
