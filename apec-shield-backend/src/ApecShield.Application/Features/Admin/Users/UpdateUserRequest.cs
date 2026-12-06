namespace ApecShield.Application.Features.Admin.Users;

/// <summary><see cref="IsMinor"/> <see langword="null"/> keeps the current value.</summary>
public sealed record UpdateUserRequest(string FullName, string PreferredLanguage, Guid? GroupId, bool? IsMinor = null);
