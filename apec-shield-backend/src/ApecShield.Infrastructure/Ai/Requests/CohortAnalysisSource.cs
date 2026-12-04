using ApecShield.Domain.Attempts;
using ApecShield.Domain.Tests;

namespace ApecShield.Infrastructure.Ai.Requests;

/// <summary>The finished attempts (with their questions and answers) of one test.</summary>
internal sealed record CohortAnalysisSource(Test Test, IReadOnlyList<Attempt> Attempts);
