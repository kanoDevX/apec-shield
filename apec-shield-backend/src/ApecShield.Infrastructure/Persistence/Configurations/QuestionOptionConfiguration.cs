using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class QuestionOptionConfiguration : IEntityTypeConfiguration<QuestionOption>
{
    public void Configure(EntityTypeBuilder<QuestionOption> builder)
    {
        builder.ToTable("QuestionOptions");
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Text).HasMaxLength(DomainLimits.OptionText).IsRequired();
        builder.HasIndex(o => new { o.QuestionId, o.OrderIndex });
    }
}
