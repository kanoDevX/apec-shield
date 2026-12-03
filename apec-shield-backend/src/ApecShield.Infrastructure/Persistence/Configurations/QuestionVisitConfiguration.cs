using ApecShield.Domain.Attempts;
using ApecShield.Domain.Questions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class QuestionVisitConfiguration : IEntityTypeConfiguration<QuestionVisit>
{
    public void Configure(EntityTypeBuilder<QuestionVisit> builder)
    {
        builder.ToTable("QuestionVisits");
        builder.HasKey(v => v.Id);
        builder.Ignore(v => v.IsOpen);
        builder.HasIndex(v => new { v.AttemptId, v.QuestionId });

        builder.HasOne<Attempt>().WithMany().HasForeignKey(v => v.AttemptId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Question>().WithMany().HasForeignKey(v => v.QuestionId).OnDelete(DeleteBehavior.NoAction);
    }
}
