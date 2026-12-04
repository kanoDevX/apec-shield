using System.Globalization;
using ApecShield.Domain.Accommodations;
using ApecShield.Domain.Common;

namespace ApecShield.Domain.Tests;

/// <summary>
/// The terms one student gets for a test (F09): window, duration and attempts after overrides, then the time
/// accommodation. Each field comes from the student's override, else the group's override, else the test.
/// <para>
/// <c>effective duration = round(base duration × multiplier + extra minutes)</c>, rounded half away from zero and
/// capped at <see cref="DomainLimits.MaxDurationMinutes"/> (600). Accommodations apply to Exam and Quiz only.
/// </para>
/// </summary>
public sealed record AttemptTerms(
    DateTimeOffset AvailableFrom,
    DateTimeOffset AvailableUntil,
    int BaseDurationMinutes,
    int DurationMinutes,
    int MaxAttempts,
    decimal TimeMultiplier,
    int AccommodationMinutes,
    bool HasOverride)
{
    public static AttemptTerms Resolve(Test test, TestOverride? student = null, TestOverride? group = null,
        StudentAccommodation? accommodation = null)
    {
        ArgumentNullException.ThrowIfNull(test);
        var baseDuration = student?.DurationMinutes ?? group?.DurationMinutes ?? test.DurationMinutes;
        var applies = accommodation is not null && test.Kind != TestKind.Practice;
        var multiplier = applies ? accommodation!.TimeMultiplier ?? 1m : 1m;
        var extra = applies ? accommodation!.ExtraMinutes ?? 0 : 0;
        return new AttemptTerms(
            student?.AvailableFrom ?? group?.AvailableFrom ?? test.AvailableFrom,
            student?.AvailableUntil ?? group?.AvailableUntil ?? test.AvailableUntil,
            baseDuration,
            EffectiveDuration(baseDuration, multiplier, extra),
            test.MaxAttempts + (student?.ExtraAttempts ?? group?.ExtraAttempts ?? 0),
            multiplier,
            extra,
            student is not null || group is not null);
    }

    /// <summary><c>round(base × multiplier + extra)</c>, capped at 600 minutes.</summary>
    public static int EffectiveDuration(int baseMinutes, decimal multiplier, int extraMinutes) =>
        (int)Math.Min(DomainLimits.MaxDurationMinutes,
            Math.Round((baseMinutes * multiplier) + extraMinutes, 0, MidpointRounding.AwayFromZero));

    public bool IsOpenAt(DateTimeOffset now, DateTimeOffset? personalUntil = null) =>
        now >= AvailableFrom && now < WindowEnd(personalUntil);

    /// <summary>The later of this window's end and a personal extension granted by a restore.</summary>
    public DateTimeOffset WindowEnd(DateTimeOffset? personalUntil) =>
        personalUntil is { } personal && personal > AvailableUntil ? personal : AvailableUntil;

    /// <summary>min(start + duration + extra, window end).</summary>
    public DateTimeOffset DeadlineFor(DateTimeOffset start, int extraMinutes = 0, DateTimeOffset? personalUntil = null)
    {
        var byDuration = start.AddMinutes(DurationMinutes + extraMinutes);
        var end = WindowEnd(personalUntil);
        return byDuration < end ? byDuration : end;
    }

    /// <summary>"+50 % time, +10 min, override" style summary for results and exports; <c>null</c> when nothing differs.</summary>
    public static string? Label(decimal timeMultiplier, int accommodationMinutes, bool hasOverride)
    {
        var parts = new List<string>(3);
        if (timeMultiplier != 1m)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{(timeMultiplier - 1m) * 100m:0.##} % time"));
        }

        if (accommodationMinutes > 0)
        {
            parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{accommodationMinutes} min"));
        }

        if (hasOverride)
        {
            parts.Add("override");
        }

        return parts.Count == 0 ? null : string.Join(", ", parts);
    }
}
