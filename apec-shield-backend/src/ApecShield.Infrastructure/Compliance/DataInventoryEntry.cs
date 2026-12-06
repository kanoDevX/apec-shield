namespace ApecShield.Infrastructure.Compliance;

/// <summary>One personal field of the record of processing.</summary>
public sealed record DataInventoryEntry(string Table, string Field, string Purpose, string Retention);
