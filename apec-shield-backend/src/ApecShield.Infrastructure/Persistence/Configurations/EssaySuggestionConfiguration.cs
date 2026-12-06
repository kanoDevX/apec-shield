using ApecShield.Domain.Ai;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class EssaySuggestionConfiguration : IEntityTypeConfiguration<EssaySuggestion>
{
    public void Configure(EntityTypeBuilder<EssaySuggestion> builder)
    {
        builder.ToTable("EssaySuggestions");
        builder.HasKey(s => s.Id);
        builder.Ignore(s => s.IsAccepted);
        builder.Property(s => s.SuggestedPoints).HasPrecision(9, 2);
        builder.Property(s => s.MaxPoints).HasPrecision(9, 2);
        builder.Property(s => s.AcceptedPoints).HasPrecision(9, 2);
        builder.Property(s => s.Justification).HasMaxLength(DomainLimits.Description).IsRequired();
        builder.Property(s => s.RubricMatchesJson).HasMaxLength(DomainLimits.AiResultJson).IsRequired();
        builder.Property(s => s.FlagsJson).HasMaxLength(DomainLimits.SmallJson);
        builder.HasIndex(s => new { s.TestId, s.QuestionId });
        builder.HasIndex(s => s.AttemptId);
        builder.HasIndex(s => s.SourceJobId);
        builder.HasOne<Test>().WithMany().HasForeignKey(s => s.TestId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Attempt>().WithMany().HasForeignKey(s => s.AttemptId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Question>().WithMany().HasForeignKey(s => s.QuestionId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<AiJob>().WithMany().HasForeignKey(s => s.SourceJobId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(s => s.AcceptedBy).OnDelete(DeleteBehavior.NoAction);
    }
}
