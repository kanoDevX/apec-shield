using ApecShield.Domain.Common;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace ApecShield.Infrastructure.Persistence.Converters;

/// <summary>Compares JSON-stored values by their serialized form (records holding lists use reference equality).</summary>
internal sealed class JsonValueComparer<T>() : ValueComparer<T?>(
    (a, b) => DomainJson.Serialize(a) == DomainJson.Serialize(b),
    v => v == null ? 0 : DomainJson.Serialize(v).GetHashCode(StringComparison.Ordinal),
    v => v == null ? null : DomainJson.Deserialize<T>(DomainJson.Serialize(v)))
    where T : class;
