using ApecShield.Domain.Bank;
using ApecShield.Domain.Common;
using ApecShield.Domain.Files;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class BankQuestionVersionConfiguration : IEntityTypeConfiguration<BankQuestionVersion>
{
    public void Configure(EntityTypeBuilder<BankQuestionVersion> builder)
    {
        builder.ToTable("BankQuestionVersions");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).ValueGeneratedNever();
        builder.Property(v => v.Text).IsRequired();
        builder.Property(v => v.Points).HasPrecision(9, 2);
        builder.Property(v => v.AiConfidence).HasPrecision(4, 3);
        builder.Property(v => v.ImageAltText).HasMaxLength(DomainLimits.AltText);
        builder.Property(v => v.Explanation).HasMaxLength(DomainLimits.Explanation);
        builder.Property(v => v.Options)
            .HasColumnName("OptionsJson")
            .HasConversion((ValueConverter)new JsonValueConverter<IReadOnlyList<OptionDraft>>(), new JsonValueComparer<IReadOnlyList<OptionDraft>>())
            .IsRequired();
        builder.Property(v => v.AnswerKey)
            .HasColumnName("AnswerKeyJson")
            .HasConversion(new JsonValueConverter<AnswerKey>(), new JsonValueComparer<AnswerKey>());

        builder.HasOne<BankQuestion>().WithMany().HasForeignKey(v => v.BankQuestionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<StoredFile>().WithMany().HasForeignKey(v => v.ImageFileId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(v => new { v.BankQuestionId, v.VersionNo }).IsUnique();
    }
}
