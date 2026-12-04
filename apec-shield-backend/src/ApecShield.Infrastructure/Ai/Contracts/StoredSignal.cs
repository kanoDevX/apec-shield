using System.Text.Json;
using ApecShield.Domain.Integrity;

namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>A signal as stored in <c>IntegrityReport.SignalsJson</c>: refs mapped back to question ids.</summary>
internal sealed record StoredSignal(string Code, RiskLevel Severity, int Weight, IReadOnlyList<Guid> QuestionIds,
    JsonElement? Evidence);
