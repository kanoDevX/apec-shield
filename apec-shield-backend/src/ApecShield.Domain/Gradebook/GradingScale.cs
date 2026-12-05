using ApecShield.Domain.Common;

namespace ApecShield.Domain.Gradebook;

/// <summary>A credit grading scale (F11, §13.2). Admin manages scales; a module picks one or uses the default.</summary>
public sealed class GradingScale : Entity, IAuditable
{
    public const string BandsInvalidCode = "GRADING_SCALE_BANDS_INVALID";

    private List<GradeBand> _bands = [];

    private GradingScale()
    {
        Name = string.Empty;
    }

    public string Name { get; private set; }

    /// <summary>Bands ordered from the highest minimum down; the last one starts at 0.</summary>
    public IReadOnlyList<GradeBand> Bands
    {
        get => _bands.AsReadOnly();
        private set => _bands = [.. value];
    }

    public bool IsDefault { get; private set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public static GradingScale Create(string name, IReadOnlyCollection<GradeBand> bands)
    {
        var scale = new GradingScale();
        scale.Update(name, bands);
        return scale;
    }

    public static GradingScale Seed(Guid id, string name, IReadOnlyCollection<GradeBand> bands)
    {
        var scale = Create(name, bands);
        scale.Id = id;
        scale.IsDefault = true;
        return scale;
    }

    public void Update(string name, IReadOnlyCollection<GradeBand> bands)
    {
        ArgumentNullException.ThrowIfNull(bands);
        Guard.That(bands.Count is >= 2 and <= DomainLimits.MaxGradeBands, BandsInvalidCode, "A scale needs 2 to 20 bands.");
        foreach (var band in bands)
        {
            Guard.That(band is not null && band.MinPercent is >= 0 and <= 100 && band.Gpa is >= 0 and <= 5
                && band.Traditional is >= 1 and <= 5 && !string.IsNullOrWhiteSpace(band.Letter)
                && band.Letter.Trim().Length <= DomainLimits.GradeLetter, BandsInvalidCode, "A band is out of range.");
        }

        Guard.That(bands.Any(b => b.MinPercent == 0), BandsInvalidCode, "One band must start at 0%.");
        Guard.That(bands.Select(b => b.MinPercent).Distinct().Count() == bands.Count, BandsInvalidCode, "Band minimums must differ.");
        Name = Guard.NotBlank(name, "GRADING_SCALE_NAME_INVALID", DomainLimits.GradingScaleName);
        _bands = bands.Select(b => b with { Letter = b.Letter.Trim() }).OrderByDescending(b => b.MinPercent).ToList();
    }

    public void SetDefault(bool isDefault) => IsDefault = isDefault;

    /// <summary>The band of a percentage (clamped to 0–100). 49.99 is below a band starting at 50.</summary>
    public GradeBand BandFor(decimal percent)
    {
        var value = Math.Clamp(percent, 0m, 100m);
        return _bands.First(b => value >= b.MinPercent);
    }
}
