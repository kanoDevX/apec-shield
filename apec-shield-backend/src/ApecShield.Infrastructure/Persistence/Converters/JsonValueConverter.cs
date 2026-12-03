using ApecShield.Domain.Common;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ApecShield.Infrastructure.Persistence.Converters;

/// <summary>Stores a polymorphic domain value as JSON using the canonical <see cref="DomainJson"/> settings.</summary>
internal sealed class JsonValueConverter<T>() : ValueConverter<T?, string>(
    value => DomainJson.Serialize(value!),
    json => DomainJson.Deserialize<T>(json)!)
    where T : class;
