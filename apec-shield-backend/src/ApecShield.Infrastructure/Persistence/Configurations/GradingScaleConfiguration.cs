using ApecShield.Domain.Academic;
using ApecShield.Domain.Common;
using ApecShield.Domain.Gradebook;
using ApecShield.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ApecShield.Infrastructure.Persistence.Configurations;

internal sealed class GradingScaleConfiguration : IEntityTypeConfiguration<GradingScale>
{
    public void Configure(EntityTypeBuilder<GradingScale> builder)
    {
        builder.ToTable("GradingScales");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Name).HasMaxLength(DomainLimits.GradingScaleName).IsRequired();
        builder.HasIndex(s => s.Name).IsUnique();
        builder.HasIndex(s => s.IsDefault).IsUnique().HasFilter("[IsDefault] = 1");
        builder.Property(s => s.Bands)
            .HasColumnName("BandsJson")
            .HasMaxLength(DomainLimits.SmallJson)
            .HasConversion((ValueConverter)new JsonValueConverter<IReadOnlyList<GradeBand>>(), new JsonValueComparer<IReadOnlyList<GradeBand>>())
            .IsRequired();
        builder.HasData(new
        {
            Id = AcademicDefaults.GradingScaleId,
            Name = KazakhstanGradingScale.Name,
            Bands = KazakhstanGradingScale.Bands,
            IsDefault = true,
            CreatedAt = SeedTime.Value,
        });
    }
}
