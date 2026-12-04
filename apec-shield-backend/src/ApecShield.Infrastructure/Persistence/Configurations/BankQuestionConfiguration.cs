using ApecShield.Domain.Bank;
using ApecShield.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class BankQuestionConfiguration : IEntityTypeConfiguration<BankQuestion>
{
    public void Configure(EntityTypeBuilder<BankQuestion> builder)
    {
        builder.ToTable("BankQuestions");
        builder.HasKey(q => q.Id);
        builder.Property(q => q.Id).ValueGeneratedNever();
        builder.Property(q => q.SearchText).HasMaxLength(DomainLimits.SearchText).IsRequired();
        builder.Property(q => q.RowVersion).IsRowVersion();

        builder.HasOne<QuestionBankCategory>().WithMany().HasForeignKey(q => q.CategoryId).OnDelete(DeleteBehavior.Restrict);

        // No foreign key to the current version: both rows are inserted together and versions are never deleted.
        builder.HasIndex(q => new { q.CategoryId, q.IsArchived });
        builder.HasIndex(q => new { q.OwnerTeacherId, q.Type, q.Difficulty });

        builder.OwnsMany(q => q.Tags, tags =>
        {
            tags.ToTable("BankQuestionTags");
            tags.WithOwner().HasForeignKey(t => t.BankQuestionId);
            tags.HasKey(t => new { t.BankQuestionId, t.Value });
            tags.Property(t => t.Value).HasColumnName("Tag").HasMaxLength(DomainLimits.Tag);
            tags.HasIndex(t => t.Value);
        });
        builder.Navigation(q => q.Tags).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
