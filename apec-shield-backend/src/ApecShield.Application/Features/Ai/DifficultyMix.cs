namespace ApecShield.Application.Features.Ai;

/// <summary>Intended share of easy / medium / hard questions in percent (sums to 100).</summary>
public sealed record DifficultyMix(int Easy, int Medium, int Hard)
{
    public static DifficultyMix Default { get; } = new(30, 50, 20);

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsValid => Easy is >= 0 and <= 100 && Medium is >= 0 and <= 100 && Hard is >= 0 and <= 100 && Easy + Medium + Hard == 100;
}
