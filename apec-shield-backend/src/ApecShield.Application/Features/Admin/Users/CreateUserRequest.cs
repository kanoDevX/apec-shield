using ApecShield.Application.Common;

namespace ApecShield.Application.Features.Admin.Users;

public sealed record CreateUserRequest(
    string Role,
    string FullName,
    string? UserName = null,
    string PreferredLanguage = LanguageCodes.English,
    Guid? GroupId = null,
    bool IsMinor = false);
