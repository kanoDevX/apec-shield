namespace ApecShield.Application.Features.Auth;

public sealed record MeResponse(AuthUserDto User, CollegeInfoDto College, SessionScope Scope);
