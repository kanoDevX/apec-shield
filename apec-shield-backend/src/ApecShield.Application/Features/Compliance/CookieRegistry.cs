namespace ApecShield.Application.Features.Compliance;

/// <summary>
/// Every cookie the API sets and every key the web app keeps in the browser (spec §14 #04, #05). The cookie policy page and
/// <c>GET /api/v1/legal/cookies/registry</c> are generated from this list, and the integration tests fail when a response
/// sets a cookie that is not listed here. All cookies are strictly necessary, so the site shows an information notice and
/// no consent banner: adding any other category needs an opt-in banner first (<see cref="CookieCategory"/>).
/// </summary>
public static class CookieRegistry
{
    public const string Access = "as_access";
    public const string Refresh = "as_refresh";
    public const string MfaTicket = "as_mfa";
    public const string Exam = "as_exam";
    public const string CsrfCookie = "as_csrf_c";
    public const string CsrfRequestToken = "XSRF-TOKEN";

    public static IReadOnlyList<CookieEntry> Cookies { get; } =
    [
        new(Access, "Keeps you signed in (short-lived access token).", "10 minutes, renewed while you use the platform",
            CookieCategory.StrictlyNecessary),
        new(Refresh, "Renews your sign-in without asking for the password again.", "12 hours for students, 7 days for staff (30 days at most)",
            CookieCategory.StrictlyNecessary),
        new(MfaTicket, "Remembers that the password step is done while you enter the authenticator code.", "5 minutes",
            CookieCategory.StrictlyNecessary),
        new(Exam, "Binds a running exam attempt to this browser.", "until the attempt ends", CookieCategory.StrictlyNecessary),
        new(CsrfCookie, "Protects forms against cross-site request forgery (secret part).", "browser session",
            CookieCategory.StrictlyNecessary),
        new(CsrfRequestToken, "Protects forms against cross-site request forgery (part the web app sends back).", "browser session",
            CookieCategory.StrictlyNecessary),
    ];

    /// <summary>Kept only in the browser (localStorage), never sent to the server.</summary>
    public static IReadOnlyList<BrowserStorageEntry> BrowserStorage { get; } =
    [
        new("theme", "Remembers light, dark or high-contrast display.", "until you clear it"),
        new("lang", "Remembers the interface language.", "until you clear it"),
        new("cookieNotice", "Remembers that you closed the cookie notice.", "until you clear it"),
        new("examReading", "Remembers your reading settings in a test (text size, line spacing, dyslexia-friendly font).", "until you clear it"),
    ];

    public static bool IsRegistered(string cookieName) =>
        Cookies.Any(c => string.Equals(c.Name, cookieName, StringComparison.Ordinal));

    /// <summary>Names of cookies in <c>Set-Cookie</c> header values that are not in the registry.</summary>
    public static IReadOnlyList<string> Unregistered(IEnumerable<string> setCookieHeaders)
    {
        ArgumentNullException.ThrowIfNull(setCookieHeaders);
        return setCookieHeaders
            .Select(h => h.Split('=', 2)[0].Trim())
            .Where(name => name.Length > 0 && !IsRegistered(name))
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }
}
