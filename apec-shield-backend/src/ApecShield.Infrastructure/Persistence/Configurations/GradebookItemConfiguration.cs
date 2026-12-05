using ApecShield.Domain.Gradebook;
using ApecShield.Domain.Modules;
using ApecShield.Domain.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class GradebookItemConfiguration : IEntityTypeConfiguration<GradebookItem>
{
    public void Configure(EntityTypeBuilder<GradebookItem> builder)
    {
        builder.ToTable("GradebookItems", t => t.HasCheckConstraint("CK_GradebookItems_Weight", "[Weight] >= 0 AND [Weight] <= 100"));
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Weight).HasPrecision(5, 2);
        builder.HasOne<Module>().WithMany().HasForeignKey(i => i.ModuleId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Test>().WithMany().HasForeignKey(i => i.TestId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(i => new { i.ModuleId, i.TestId }).IsUnique();
        builder.HasIndex(i => i.TestId);
    }
}
