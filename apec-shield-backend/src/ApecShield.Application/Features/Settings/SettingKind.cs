namespace ApecShield.Application.Features.Settings;

public enum SettingKind
{
    Text = 0,
    Number = 1,
    Boolean = 2,
    Id = 3,
    TimeZone = 4,
    Email = 5,

    /// <summary>Kazakhstan business identification number: exactly 12 digits.</summary>
    Bin = 6,
}
