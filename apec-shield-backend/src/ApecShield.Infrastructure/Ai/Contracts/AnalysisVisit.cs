namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>One stay on a question; offsets are ms after the attempt started.</summary>
internal sealed record AnalysisVisit(string QuestionRef, long EnteredOffsetMs, long? LeftOffsetMs);
