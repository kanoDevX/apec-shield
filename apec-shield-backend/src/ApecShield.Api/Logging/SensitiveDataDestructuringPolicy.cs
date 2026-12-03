using System.Collections.Concurrent;
using System.Reflection;
using ApecShield.Application.Common.Logging;
using Serilog.Core;
using Serilog.Events;

namespace ApecShield.Api.Logging;

/// <summary>
/// When an object is destructured into a log event (<c>{@Value}</c>), properties marked with
/// <see cref="SensitiveAttribute"/> are replaced by <c>***</c> (spec §10 #19).
/// </summary>
internal sealed class SensitiveDataDestructuringPolicy : IDestructuringPolicy
{
    private const string Mask = "***";
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]?> SensitiveTypes = new();

    public bool TryDestructure(object value, ILogEventPropertyValueFactory propertyValueFactory, out LogEventPropertyValue result)
    {
        var properties = SensitiveTypes.GetOrAdd(value.GetType(), Inspect);
        if (properties is null)
        {
            result = null!;
            return false;
        }

        var logProperties = new List<LogEventProperty>(properties.Length);
        foreach (var property in properties)
        {
            var logValue = property.IsDefined(typeof(SensitiveAttribute), inherit: true)
                ? new ScalarValue(Mask)
                : propertyValueFactory.CreatePropertyValue(property.GetValue(value), destructureObjects: true);
            logProperties.Add(new LogEventProperty(property.Name, logValue));
        }

        result = new StructureValue(logProperties, value.GetType().Name);
        return true;
    }

    /// <summary>Returns the readable properties when at least one is sensitive; otherwise <see langword="null"/>.</summary>
    private static PropertyInfo[]? Inspect(Type type)
    {
        var properties = type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0)
            .ToArray();

        return properties.Any(p => p.IsDefined(typeof(SensitiveAttribute), inherit: true)) ? properties : null;
    }
}
