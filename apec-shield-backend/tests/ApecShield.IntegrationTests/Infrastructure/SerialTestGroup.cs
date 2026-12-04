namespace ApecShield.IntegrationTests.Infrastructure;

/// <summary>
/// Test classes that run on their own after the parallel ones: the 30-student scenario (heavy load) and classes
/// with timing requirements (e.g. 200 students imported in under 5 s), which CPU contention would distort.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public static class SerialTestGroup
{
    public const string Name = "Serial (heavy or timing-sensitive)";
}
