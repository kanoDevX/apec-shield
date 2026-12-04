using ApecShield.Domain.Common;
using ApecShield.Domain.Groups;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class TestOverrideConfiguration : IEntityTypeConfiguration<TestOverride>
{
    public void Configure(EntityTypeBuilder<TestOverride> builder)
    {
        builder.ToTable("TestOverrides", t => t.HasCheckConstraint("CK_TestOverrides_OneTarget",
            "([StudentId] IS NULL AND [GroupId] IS NOT NULL) OR ([StudentId] IS NOT NULL AND [GroupId] IS NULL)"));
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Reason).HasMaxLength(DomainLimits.Reason).IsRequired();

        builder.HasOne<Test>().WithMany().HasForeignKey(o => o.TestId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(o => o.StudentId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<StudentGroup>().WithMany().HasForeignKey(o => o.GroupId).OnDelete(DeleteBehavior.NoAction);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(o => o.UpdatedBy).OnDelete(DeleteBehavior.NoAction);

        // One override per student and per group on a test.
        builder.HasIndex(o => new { o.TestId, o.StudentId }).IsUnique().HasFilter("[StudentId] IS NOT NULL");
        builder.HasIndex(o => new { o.TestId, o.GroupId }).IsUnique().HasFilter("[GroupId] IS NOT NULL");
    }
}
