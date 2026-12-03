using ApecShield.Application.Common.Logging;

namespace ApecShield.Application.Features.Admin.Users;

/// <summary>The account plus its temporary password, returned exactly once.</summary>
public sealed record CreatedUserResponse(AdminUserDto User, [property: Sensitive] string TemporaryPassword);
