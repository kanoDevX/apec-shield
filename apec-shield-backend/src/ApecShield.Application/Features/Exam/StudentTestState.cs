namespace ApecShield.Application.Features.Exam;

/// <summary>What a student can do with a test right now (computed by the server, never stored).</summary>
public enum StudentTestState
{
    /// <summary>The test window has not opened yet.</summary>
    Upcoming = 0,

    /// <summary>The student may start an attempt.</summary>
    Available = 1,

    /// <summary>An attempt is running (or paused by the teacher).</summary>
    InProgress = 2,

    /// <summary>The teacher restored a terminated attempt; the student may continue it.</summary>
    ResumeAllowed = 3,

    /// <summary>All attempts are used and the last one was submitted.</summary>
    Completed = 4,

    /// <summary>The last attempt was terminated; the teacher decides what happens next.</summary>
    Terminated = 5,

    /// <summary>The window passed without any attempt.</summary>
    Missed = 6,
}
