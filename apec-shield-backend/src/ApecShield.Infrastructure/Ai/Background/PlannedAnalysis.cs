using ApecShield.Domain.Common;

namespace ApecShield.Infrastructure.Ai.Background;

/// <summary>An analysis the planner is about to queue.</summary>
internal sealed record PlannedAnalysis(Guid TargetId, Guid TestId, Guid OwnerId, ContentLanguage Language);
