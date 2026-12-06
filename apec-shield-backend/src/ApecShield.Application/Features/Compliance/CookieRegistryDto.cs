namespace ApecShield.Application.Features.Compliance;

public sealed record CookieRegistryDto(IReadOnlyList<CookieEntry> Cookies, IReadOnlyList<BrowserStorageEntry> BrowserStorage,
    bool ConsentBannerRequired);
