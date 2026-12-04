using ApecShield.Domain.Sessions;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class ExamSessionParticipantConfiguration : IEntityTypeConfiguration<ExamSessionParticipant>
{
    public void Configure(EntityTypeBuilder<ExamSessionParticipant> builder)
    {
        builder.ToTable("ExamSessionParticipants");
        builder.HasKey(p => new { p.SessionId, p.StudentId });
        builder.Ignore(p => p.IsKicked);

        builder.HasOne<ExamSession>().WithMany().HasForeignKey(p => p.SessionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(p => p.StudentId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(p => new { p.TestId, p.StudentId });
    }
}
