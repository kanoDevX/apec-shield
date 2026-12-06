namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>Translation options stored with the job (<c>AiJob.ParametersJson</c>), needed when the result is applied.</summary>
internal sealed record TranslationParameters(string SourceLanguage, string TargetLanguage);
