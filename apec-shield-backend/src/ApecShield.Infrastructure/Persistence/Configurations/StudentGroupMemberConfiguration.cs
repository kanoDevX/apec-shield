using ApecShield.Domain.Groups;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class StudentGroupMemberConfiguration : IEntityTypeConfiguration<StudentGroupMember>
{
    public void Configure(EntityTypeBuilder<StudentGroupMember> builder)
    {
        builder.ToTable("StudentGroupMembers");
        builder.HasKey(m => new { m.GroupId, m.StudentId });

        // A student belongs to at most one group; archiving a group releases its members.
        builder.HasIndex(m => m.StudentId).IsUnique();
        builder.HasOne<AppUser>().WithMany().HasForeignKey(m => m.StudentId).OnDelete(DeleteBehavior.Cascade);
    }
}
