using System.Text.Json.Serialization;

namespace ApecShield.Domain.Questions.Keys;

[JsonConverter(typeof(JsonStringEnumConverter<ToleranceType>))]
public enum ToleranceType
{
    Absolute = 0,
    Relative = 1,
}
