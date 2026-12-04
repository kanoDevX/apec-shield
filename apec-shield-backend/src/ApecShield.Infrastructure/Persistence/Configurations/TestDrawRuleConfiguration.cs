using ApecShield.Domain.Bank;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class TestDrawRuleConfiguration : IEntityTypeConfiguration<TestDrawRule>
{
    public void Configure(EntityTypeBuilder<TestDrawRule> builder)
    {
        builder.ToTable("TestDrawRules");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.PointsEach).HasPrecision(9, 2);
        builder.Property(r => r.ResolvedPoints).HasPrecision(9, 2);
        builder.Property(r => r.Tags)
            .HasColumnName("TagsJson")
            .HasMaxLength(Domain.Common.DomainLimits.SmallJson)
            .HasConversion((ValueConverter)new JsonValueConverter<IReadOnlyList<string>>(), new JsonValueComparer<IReadOnlyList<string>>())
            .IsRequired();

        // A category referenced by a draw rule cannot be deleted (it is not empty for the rule's purpose).
        builder.HasOne<QuestionBankCategory>().WithMany().HasForeignKey(r => r.CategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => new { r.TestId, r.OrderIndex });
    }
}
