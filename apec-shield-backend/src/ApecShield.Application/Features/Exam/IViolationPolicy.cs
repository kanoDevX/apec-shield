using ApecShield.Domain.Attempts;
using ApecShield.Domain.Tests;

namespace ApecShield.Application.Features.Exam;

/// <summary>
/// Decides what a violation does (log, warn, terminate) from the test's anti-cheat settings, records
/// the event with server time and performs the termination side effects. Changes are added to the
/// current unit of work; the caller saves.
/// </summary>
public interface IViolationPolicy
{
    Task<ViolationOutcomeDto> ApplyAsync(Attempt attempt, AntiCheatSettings rules, ViolationReport report,
        CancellationToken cancellationToken);
}
