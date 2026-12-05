using ApecShield.Application.Common;
using ApecShield.Application.Common.Logging;
using ApecShield.Domain.Tests;

namespace ApecShield.Application.Features.Tests;

/// <summary>
/// Create or replace a test's settings. Omitted values take the safe defaults of spec §6.1.
/// </summary>
/// <remarks>
/// <c>AccessCode</c>: New access code; <c>null</c> keeps the current one.<br/>
/// <c>RemoveAccessCode</c>: Removes the access code.<br/>
/// <c>RowVersion</c>: Required on update (optimistic concurrency).<br/>
/// <c>Kind</c>: Exam, Quiz or Practice (F10); on create an omitted <c>AntiCheat</c> takes the kind's preset.<br/>
/// <c>RequireSession</c>: students may start only through an open classroom session (F07).<br/>
/// <c>AllowedNetworkIds</c>: the test may be taken only from these named networks (F08).<br/>
/// <c>AppealWindowDays</c>: days students may appeal after the review opens, 0 = no appeals (F13); <c>null</c> keeps the current value (3 on create).<br/>
/// </remarks>
public sealed record SaveTestRequest(
    string Title,
    DateTimeOffset AvailableFrom,
    DateTimeOffset AvailableUntil,
    int DurationMinutes = 45,
    string Language = LanguageCodes.English,
    string? Description = null,
    string? Instructions = null,
    int MaxAttempts = 1,
    bool ShuffleQuestions = true,
    bool ShuffleOptions = true,
    int? QuestionsPerAttempt = null,
    NavigationMode NavigationMode = NavigationMode.Free,
    ResultVisibility ResultVisibility = ResultVisibility.ScoreOnly,
    decimal PassingPercent = 50,
    AntiCheatSettings? AntiCheat = null,
    [property: Sensitive] string? AccessCode = null,
    bool RemoveAccessCode = false,
    string? RowVersion = null,
    TestKind Kind = TestKind.Exam,
    bool RequireSession = false,
    IReadOnlyList<Guid>? AllowedNetworkIds = null,
    int? AppealWindowDays = null);
