namespace ApecShield.Infrastructure.Results;

/// <summary>A student on a test's results: name and whether they are still assigned to the module.</summary>
internal sealed record StudentFacts(Guid Id, string FullName, string UserName, bool Assigned);
