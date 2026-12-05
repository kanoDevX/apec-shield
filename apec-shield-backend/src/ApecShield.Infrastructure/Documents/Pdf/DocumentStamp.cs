namespace ApecShield.Infrastructure.Documents.Pdf;

/// <summary>What every official document prints in its header and footer.</summary>
internal sealed record DocumentStamp(string College, string Number, string VerifyUrl, DateTimeOffset IssuedAt, string IssuedBy, TimeZoneInfo TimeZone)
{
    public string Local(DateTimeOffset? value, string format = "dd.MM.yyyy HH:mm") =>
        value is { } v ? TimeZoneInfo.ConvertTime(v, TimeZone).ToString(format, System.Globalization.CultureInfo.InvariantCulture) : "—";
}
