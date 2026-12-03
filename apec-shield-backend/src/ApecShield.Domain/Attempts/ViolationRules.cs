namespace ApecShield.Domain.Attempts;

public static class ViolationRules
{
    /// <summary>
    /// Types that end the attempt (subject to the test's ViolationMode). <see cref="ViolationType.ExtendedDisplay"/>
    /// terminates only when the test blocks extended displays.
    /// </summary>
    public static bool IsTerminating(ViolationType type, bool blockExtendedDisplay = false) => type switch
    {
        ViolationType.TabHidden or ViolationType.WindowBlur or ViolationType.FullscreenExit
            or ViolationType.PageUnload or ViolationType.MultipleSessions or ViolationType.HeartbeatLost
            or ViolationType.ClientTampering or ViolationType.NetworkNotAllowed => true,
        ViolationType.ExtendedDisplay => blockExtendedDisplay,
        _ => false,
    };

    /// <summary>Types the server detects itself; clients may never report them.</summary>
    public static bool IsServerDetected(ViolationType type) => type is ViolationType.MultipleSessions
        or ViolationType.HeartbeatLost or ViolationType.ClientTampering or ViolationType.NetworkNotAllowed
        or ViolationType.NetworkChanged or ViolationType.AnswerTooFast or ViolationType.UnservedQuestionAnswer
        or ViolationType.ClockDrift;
}
