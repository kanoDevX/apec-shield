namespace ApecShield.Application.Features.Compliance;

public sealed record CookieEntry(string Name, string Purpose, string Lifetime, CookieCategory Category);
