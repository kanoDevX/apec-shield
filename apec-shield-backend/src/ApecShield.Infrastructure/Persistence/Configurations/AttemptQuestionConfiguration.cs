using ApecShield.Domain.Attempts;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Answers;
using ApecShield.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class AttemptQuestionConfiguration : IEntityTypeConfiguration<AttemptQuestion>
{
    public void Configure(EntityTypeBuilder<AttemptQuestion> builder)
    {
        builder.ToTable("AttemptQuestions");
        builder.HasKey(q => new { q.AttemptId, q.QuestionId });
        builder.HasIndex(q => new { q.AttemptId, q.Position }).IsUnique();

        builder.Property(q => q.OptionOrderJson).HasMaxLength(DomainLimits.SmallJson).IsUnicode(false);

        // Calculated questions (BE11): the drawn values and the expected answer stay server-side.
        builder.Property(q => q.VariablesJson).HasMaxLength(1000).IsUnicode(false);
        builder.Property(q => q.Answer)
            .HasColumnName("AnswerJson")
            .HasConversion(new JsonValueConverter<QuestionAnswer>(), new JsonValueComparer<QuestionAnswer>());
        builder.Property(q => q.PointsAwarded).HasPrecision(9, 2);
        builder.Property(q => q.TeacherComment).HasMaxLength(DomainLimits.TeacherComment);

        builder.HasOne<Question>().WithMany().HasForeignKey(q => q.QuestionId).OnDelete(DeleteBehavior.NoAction);

        // Statistics per bank version across tests.
        builder.HasIndex(q => q.QuestionVersionId).HasFilter("[QuestionVersionId] IS NOT NULL");
    }
}
