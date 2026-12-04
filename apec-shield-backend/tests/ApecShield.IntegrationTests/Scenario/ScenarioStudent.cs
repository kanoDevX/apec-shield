using ApecShield.IntegrationTests.Infrastructure;

namespace ApecShield.IntegrationTests.Scenario;

/// <summary>A student of the scenario with a full session (personal password already set).</summary>
public sealed record ScenarioStudent(Guid Id, string UserName, ApiClient Client);
