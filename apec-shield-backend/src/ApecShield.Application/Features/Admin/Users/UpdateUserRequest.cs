namespace ApecShield.Application.Features.Admin.Users;

public sealed record UpdateUserRequest(string FullName, string PreferredLanguage, Guid? GroupId);
