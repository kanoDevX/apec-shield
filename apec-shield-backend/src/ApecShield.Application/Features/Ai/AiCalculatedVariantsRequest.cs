namespace ApecShield.Application.Features.Ai;

/// <summary>A numeric question of a test to turn into a calculated (parametric) one.</summary>
public sealed record AiCalculatedVariantsRequest(Guid QuestionId);
