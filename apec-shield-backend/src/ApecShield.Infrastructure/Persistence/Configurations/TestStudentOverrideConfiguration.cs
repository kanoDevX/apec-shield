using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class TestStudentOverrideConfiguration : IEntityTypeConfiguration<TestStudentOverride>
{
    public void Configure(EntityTypeBuilder<TestStudentOverride> builder)
    {
        builder.ToTable("TestStudentOverrides");
        builder.HasKey(o => new { o.TestId, o.StudentId });
        builder.HasIndex(o => o.StudentId);

        builder.HasOne<Test>().WithMany().HasForeignKey(o => o.TestId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(o => o.StudentId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(o => o.UpdatedBy).OnDelete(DeleteBehavior.NoAction);
    }
}
