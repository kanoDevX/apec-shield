using ApecShield.Domain.Bank;
using ApecShield.Domain.Files;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class QuestionConfiguration : IEntityTypeConfiguration<Question>
{
    public void Configure(EntityTypeBuilder<Question> builder)
    {
        builder.ToTable("Questions");
        builder.HasKey(q => q.Id);

        // nvarchar(max) in the database; the domain caps it at DomainLimits.QuestionText characters.
        builder.Property(q => q.Text).IsRequired();
        builder.Property(q => q.ImageAltText).HasMaxLength(Domain.Common.DomainLimits.AltText);
        builder.Property(q => q.Explanation).HasMaxLength(Domain.Common.DomainLimits.Explanation);
        builder.Property(q => q.Points).HasPrecision(9, 2);
        builder.Property(q => q.AiConfidence).HasPrecision(4, 3);
        builder.Property(q => q.RowVersion).IsRowVersion();

        builder.Property(q => q.AnswerKey)
            .HasColumnName("AnswerKeyJson")
            .HasConversion(new JsonValueConverter<AnswerKey>(), new JsonValueComparer<AnswerKey>());

        builder.HasOne<StoredFile>().WithMany().HasForeignKey(q => q.ImageFileId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(q => new { q.TestId, q.OrderIndex });

        // Bank links. Bank questions and versions are never deleted (archived / immutable), so plain foreign keys.
        builder.HasOne<BankQuestion>().WithMany().HasForeignKey(q => q.BankQuestionId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<BankQuestionVersion>().WithMany().HasForeignKey(q => q.BankQuestionVersionId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<Domain.Tests.TestDrawRule>().WithMany().HasForeignKey(q => q.DrawRuleId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(q => q.BankQuestionId).HasFilter("[BankQuestionId] IS NOT NULL");

        builder.HasMany(q => q.Options).WithOne().HasForeignKey(o => o.QuestionId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(q => q.Options).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
