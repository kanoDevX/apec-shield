using ApecShield.Application.Common;
using ApecShield.Application.Common.Logging;

namespace ApecShield.Application.Features.Setup;

public sealed record SetupAdminRequest(
    [property: Sensitive] string BootstrapSecret,
    string UserName,
    string FullName,
    [property: Sensitive] string Password,
    string PreferredLanguage = LanguageCodes.English);
