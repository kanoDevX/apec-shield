namespace ApecShield.Domain.Documents;

/// <summary>What a document is about: always a module, and optionally a test, a student and an attempt.</summary>
public sealed record DocumentSubject(Guid ModuleId, Guid? TestId = null, Guid? StudentId = null, Guid? AttemptId = null);
