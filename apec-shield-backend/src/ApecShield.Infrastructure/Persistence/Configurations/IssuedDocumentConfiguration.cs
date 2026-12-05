using ApecShield.Domain.Common;
using ApecShield.Domain.Documents;
using ApecShield.Domain.Modules;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class IssuedDocumentConfiguration : IEntityTypeConfiguration<IssuedDocument>
{
    public void Configure(EntityTypeBuilder<IssuedDocument> builder)
    {
        builder.ToTable("IssuedDocuments");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever(); // random v4: the id is the verification token
        builder.Property(d => d.Number).HasMaxLength(DomainLimits.DocumentNumber).IsUnicode(false).IsRequired();
        builder.Property(d => d.Language).HasMaxLength(5).IsUnicode(false).IsRequired();
        builder.Property(d => d.Sha256).HasMaxLength(DomainLimits.HashHex).IsUnicode(false).IsFixedLength().IsRequired();
        builder.HasOne<Module>().WithMany().HasForeignKey(d => d.ModuleId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(d => d.IssuedBy).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(d => d.Number).IsUnique();
        builder.HasIndex(d => new { d.ModuleId, d.IssuedAt });
        builder.HasIndex(d => d.ExpiresAt);
    }
}
