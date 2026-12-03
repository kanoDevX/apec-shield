using ApecShield.Application.Common.Results;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace ApecShield.Infrastructure.Persistence;

/// <summary>Optimistic concurrency with SQL Server <c>rowversion</c> values exchanged as base64 strings.</summary>
internal static class RowVersions
{
    public const string RequiredCode = "ROW_VERSION_REQUIRED";

    /// <summary>Every versioned entity names its concurrency token <c>RowVersion</c>.</summary>
    private const string PropertyName = "RowVersion";
    private const int Length = 8;

    public static string Encode(byte[] value) => Convert.ToBase64String(value);

    /// <summary>
    /// Makes the next <c>SaveChanges</c> fail with a concurrency conflict when the row changed since the
    /// client read <paramref name="expected"/>. Returns a validation error when the value is missing or malformed.
    /// </summary>
    public static Error? Expect(EntityEntry entry, string? expected)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Span<byte> buffer = stackalloc byte[Length];
        if (string.IsNullOrWhiteSpace(expected) || !Convert.TryFromBase64String(expected, buffer, out var written)
            || written != Length)
        {
            return Error.Validation(RequiredCode, [new FieldError("rowVersion", RequiredCode)]);
        }

        entry.Property(PropertyName).OriginalValue = buffer.ToArray();
        return null;
    }
}
