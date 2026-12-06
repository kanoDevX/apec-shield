namespace ApecShield.Domain.Common;

/// <summary>
/// Marks a property that holds personal data (spec §14 #07). <c>docs/DATA_INVENTORY.md</c> — the record of processing — is
/// generated from these attributes (<c>dotnet run --project tools/DataInventory</c>); an architecture test fails when a new
/// property that looks like personal data has neither this attribute nor an allow-list entry.
/// </summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class PersonalDataAttribute : Attribute
{
    /// <summary>Why the platform keeps the value.</summary>
    public string Purpose { get; init; } = string.Empty;

    /// <summary>How long it is kept.</summary>
    public string Retention { get; init; } = string.Empty;
}
