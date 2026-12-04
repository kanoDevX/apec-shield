using ApecShield.Domain.Common;
using ApecShield.Domain.Modules;
using ApecShield.Domain.Tests;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class TestConfiguration : IEntityTypeConfiguration<Test>
{
    public void Configure(EntityTypeBuilder<Test> builder)
    {
        builder.ToTable("Tests");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Title).HasMaxLength(DomainLimits.TestTitle).IsRequired();
        builder.Property(t => t.Description).HasMaxLength(DomainLimits.Description);
        builder.Property(t => t.Instructions).HasMaxLength(DomainLimits.Instructions);
        builder.Property(t => t.Language).HasMaxLength(2);
        builder.Property(t => t.AccessCodeHash).HasMaxLength(DomainLimits.AccessCodeHash);
        builder.Property(t => t.PassingPercent).HasPrecision(5, 2);
        builder.Property(t => t.RowVersion).IsRowVersion();

        builder.ComplexProperty(t => t.AntiCheat, anti =>
        {
            anti.Property(a => a.ViolationMode).HasColumnName("AntiCheat_ViolationMode");
            anti.Property(a => a.MaxWarnings).HasColumnName("AntiCheat_MaxWarnings");
            anti.Property(a => a.RequireFullscreen).HasColumnName("AntiCheat_RequireFullscreen");
            anti.Property(a => a.BlurToleranceMs).HasColumnName("AntiCheat_BlurToleranceMs");
            anti.Property(a => a.BlockClipboard).HasColumnName("AntiCheat_BlockClipboard");
            anti.Property(a => a.BlockExtendedDisplay).HasColumnName("AntiCheat_BlockExtendedDisplay");
            anti.Property(a => a.HeartbeatTimeoutSeconds).HasColumnName("AntiCheat_HeartbeatTimeoutSeconds");
            anti.Property(a => a.ShowViolationRulesBeforeStart).HasColumnName("AntiCheat_ShowRulesBeforeStart");
        });

        builder.HasOne<Module>().WithMany().HasForeignKey(t => t.ModuleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(t => new { t.ModuleId, t.Status });

        builder.HasMany(t => t.Questions).WithOne().HasForeignKey(q => q.TestId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(t => t.Questions).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(t => t.FixedQuestions); // a filtered view of Questions, not a navigation

        builder.HasMany(t => t.DrawRules).WithOne().HasForeignKey(r => r.TestId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(t => t.DrawRules).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(t => t.AllowedNetworks).WithOne().HasForeignKey(n => n.TestId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(t => t.AllowedNetworks).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Ignore(t => t.IsPractice);

        builder.HasQueryFilter(QueryFilters.SoftDelete, t => !t.IsArchived);
    }
}
