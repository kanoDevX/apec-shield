namespace ApecShield.Application.Features.Modules;

public sealed record StudentLookupDto(Guid Id, string FullName, string UserName, Guid? GroupId, string? GroupName);
