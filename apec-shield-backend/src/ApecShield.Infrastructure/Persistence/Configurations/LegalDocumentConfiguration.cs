using ApecShield.Domain.Common;
using ApecShield.Domain.Compliance;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class LegalDocumentConfiguration : IEntityTypeConfiguration<LegalDocument>
{
    public void Configure(EntityTypeBuilder<LegalDocument> builder)
    {
        builder.ToTable("LegalDocuments");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.Language).HasMaxLength(5).IsUnicode(false).IsRequired();
        builder.Property(d => d.Title).HasMaxLength(DomainLimits.LegalTitle).IsRequired();
        builder.Property(d => d.BodyMarkdown).HasMaxLength(DomainLimits.LegalBody).IsRequired();
        builder.Ignore(d => d.IsPublished);
        builder.HasIndex(d => new { d.Kind, d.Version, d.Language }).IsUnique();
        builder.HasOne<AppUser>().WithMany().HasForeignKey(d => d.UpdatedBy).OnDelete(DeleteBehavior.NoAction);
    }
}
