using ApecShield.Domain.Bank;
using ApecShield.Domain.Common;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class BankShareConfiguration : IEntityTypeConfiguration<BankShare>
{
    public void Configure(EntityTypeBuilder<BankShare> builder)
    {
        builder.ToTable("BankShares");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.CategoryPath).HasMaxLength(DomainLimits.CategoryPath).IsUnicode(false).IsRequired();

        builder.HasOne<QuestionBankCategory>().WithMany().HasForeignKey(s => s.CategoryId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(s => s.TeacherId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(s => new { s.CategoryId, s.TeacherId }).IsUnique();
        builder.HasIndex(s => new { s.TeacherId, s.OwnerTeacherId });
    }
}
