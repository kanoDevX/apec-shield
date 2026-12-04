namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>Import options stored with the job until it is dispatched (<c>AiJob.ParametersJson</c>).</summary>
internal sealed record ImportParameters(bool SuggestAnswers, decimal DefaultPoints, string FileName);
