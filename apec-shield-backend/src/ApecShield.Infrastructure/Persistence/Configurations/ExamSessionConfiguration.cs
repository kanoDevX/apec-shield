using ApecShield.Domain.Common;
using ApecShield.Domain.Sessions;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class ExamSessionConfiguration : IEntityTypeConfiguration<ExamSession>
{
    public void Configure(EntityTypeBuilder<ExamSession> builder)
    {
        builder.ToTable("ExamSessions");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Room).HasMaxLength(DomainLimits.Room).IsRequired();
        builder.Property(s => s.PinSecret).HasMaxLength(512).IsRequired();
        builder.Property(s => s.RowVersion).IsRowVersion();

        builder.HasOne<Test>().WithMany().HasForeignKey(s => s.TestId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AppUser>().WithMany().HasForeignKey(s => s.TeacherId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(s => new { s.TestId, s.Status });
    }
}
