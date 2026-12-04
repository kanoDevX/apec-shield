using ApecShield.Domain.Bank;
using ApecShield.Domain.Common;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class QuestionBankCategoryConfiguration : IEntityTypeConfiguration<QuestionBankCategory>
{
    public void Configure(EntityTypeBuilder<QuestionBankCategory> builder)
    {
        builder.ToTable("QuestionBankCategories");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Name).HasMaxLength(DomainLimits.CategoryName).IsRequired();

        // ASCII ids and slashes: varchar keeps the prefix index small and LIKE 'prefix%' sargable.
        builder.Property(c => c.Path).HasMaxLength(DomainLimits.CategoryPath).IsUnicode(false).IsRequired();
        builder.Property(c => c.RowVersion).IsRowVersion();

        builder.HasOne<AppUser>().WithMany().HasForeignKey(c => c.OwnerTeacherId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<QuestionBankCategory>().WithMany().HasForeignKey(c => c.ParentId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(c => c.Path).IsUnique();
        builder.HasIndex(c => new { c.OwnerTeacherId, c.ParentId, c.Name }).IsUnique();
    }
}
