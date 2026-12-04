namespace ApecShield.Domain.Tests;

/// <summary>What a test is for (F10). The kind sets presets the teacher can still adjust and a few hard rules.</summary>
public enum TestKind
{
    /// <summary>Full lockdown, one attempt, results after the test closes.</summary>
    Exam = 0,

    /// <summary>Lockdown with warnings, a few attempts, results right after submitting.</summary>
    Quiz = 1,

    /// <summary>No lockdown and no violations, unlimited attempts, instant feedback, never graded.</summary>
    Practice = 2,
}
