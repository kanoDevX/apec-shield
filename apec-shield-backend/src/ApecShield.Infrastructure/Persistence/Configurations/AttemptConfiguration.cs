using ApecShield.Domain.Attempts;
using ApecShield.Domain.Common;
using ApecShield.Domain.Sessions;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class AttemptConfiguration : IEntityTypeConfiguration<Attempt>
{
    /// <summary>Name of the filtered unique index that allows one active attempt per student and test.</summary>
    public const string OneActiveAttemptIndex = "UX_Attempts_OneActivePerStudentAndTest";

    public void Configure(EntityTypeBuilder<Attempt> builder)
    {
        builder.ToTable("Attempts");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.ExamSessionTokenHash).HasMaxLength(DomainLimits.HashHex).IsUnicode(false).IsRequired();
        builder.Property(a => a.StartIpHash).HasMaxLength(DomainLimits.HashHex).IsUnicode(false);
        builder.Property(a => a.StartUserAgent).HasMaxLength(DomainLimits.UserAgent);
        builder.Property(a => a.EndedReason).HasMaxLength(DomainLimits.EndedReason).IsUnicode(false);
        builder.Property(a => a.Score).HasPrecision(9, 2);
        builder.Property(a => a.MaxScore).HasPrecision(9, 2);
        builder.Property(a => a.Percent).HasPrecision(5, 2);
        builder.Property(a => a.TimeMultiplier).HasPrecision(3, 2);
        builder.Property(a => a.RowVersion).IsRowVersion();

        builder.HasOne<Test>().WithMany().HasForeignKey(a => a.TestId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(a => a.StudentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ExamSession>().WithMany().HasForeignKey(a => a.ExamSessionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => a.ExamSessionId);

        builder.HasIndex(a => new { a.TestId, a.StudentId, a.AttemptNumber }).IsUnique();

        var active = string.Join(", ", AttemptStatusRules.Active.Select(s => $"'{s}'"));
        builder.HasIndex(a => new { a.TestId, a.StudentId })
            .HasDatabaseName(OneActiveAttemptIndex)
            .IsUnique()
            .HasFilter($"[Status] IN ({active})");

        // Used by the background services that end stale and expired attempts.
        builder.HasIndex(a => new { a.Status, a.DeadlineAt });
        builder.HasIndex(a => a.ExamSessionTokenHash);

        builder.HasMany(a => a.Questions).WithOne().HasForeignKey(q => q.AttemptId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(a => a.Questions).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
