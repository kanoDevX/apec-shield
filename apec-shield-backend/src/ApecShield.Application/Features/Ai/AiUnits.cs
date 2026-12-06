namespace ApecShield.Application.Features.Ai;

/// <summary>Units of the daily per-teacher AI budget a request uses (BE15).</summary>
public static class AiUnits
{
    /// <summary>Generation and translation: 1 unit per started 10 questions.</summary>
    public static int Questions(int count) => Math.Max(1, (count + 9) / 10);

    /// <summary>Essay assist: 1 unit per started 5 essays.</summary>
    public static int Essays(int count) => Math.Max(1, (count + 4) / 5);
}
