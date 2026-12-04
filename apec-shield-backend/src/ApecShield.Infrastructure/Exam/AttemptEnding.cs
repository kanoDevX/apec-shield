namespace ApecShield.Infrastructure.Exam;

/// <summary>How an attempt leaves <c>InProgress</c>.</summary>
internal enum AttemptEnding
{
    Submit = 0,
    Timeout = 1,
    Violation = 2,
    ConnectionLost = 3,
}
