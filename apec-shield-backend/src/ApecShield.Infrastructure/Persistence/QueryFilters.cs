namespace ApecShield.Infrastructure.Persistence;

/// <summary>Names of the global query filters (use with <c>IgnoreQueryFilters([...])</c>).</summary>
public static class QueryFilters
{
    /// <summary>Hides archived modules and tests.</summary>
    public const string SoftDelete = "SoftDelete";

    /// <summary>For <c>IgnoreQueryFilters</c> inside expression trees, which cannot contain collection expressions.</summary>
    public static readonly string[] SoftDeleteOnly = [SoftDelete];
}
