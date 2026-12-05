namespace ApecShield.Domain.Gradebook;

/// <summary>The default Kazakhstan credit grading scale of §13.2 (seeded; Admin can edit it).</summary>
public static class KazakhstanGradingScale
{
    public const string Name = "Kazakhstan credit scale";

    public static IReadOnlyList<GradeBand> Bands { get; } =
    [
        new(95, "A", 4.00m, 5),
        new(90, "A−", 3.67m, 5),
        new(85, "B+", 3.33m, 4),
        new(80, "B", 3.00m, 4),
        new(75, "B−", 2.67m, 4),
        new(70, "C+", 2.33m, 3),
        new(65, "C", 2.00m, 3),
        new(60, "C−", 1.67m, 3),
        new(55, "D+", 1.33m, 3),
        new(50, "D", 1.00m, 3),
        new(0, "F", 0.00m, 2),
    ];
}
