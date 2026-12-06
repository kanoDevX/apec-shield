using ApecShield.Application.Features.Exam;

namespace ApecShield.Api.Security;

/// <summary>
/// The exam session cookie <c>as_exam</c> = <c>{attemptId}.{token}</c> (spec §6.3.2): HttpOnly, Secure,
/// SameSite=Strict, host-only, <c>Path=/</c> so that both <c>/api/v1/me/attempts/*</c> and
/// <c>/hubs/exam</c> receive it. A student has at most one active attempt, hence one cookie.
/// </summary>
internal static class ExamCookie
{
    public const string Name = Application.Features.Compliance.CookieRegistry.Exam;

    public static void Write(HttpResponse response, ExamSessionTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentNullException.ThrowIfNull(ticket);
        response.Cookies.Append(Name, ticket.CookieValue, Options(ticket.ExpiresAt));
    }

    public static void Clear(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        response.Cookies.Delete(Name, Options(expires: null));
    }

    /// <summary>The token part of the cookie when it belongs to <paramref name="attemptId"/>; otherwise <see langword="null"/>.</summary>
    public static string? ReadToken(HttpRequest request, Guid attemptId)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!request.Cookies.TryGetValue(Name, out var value) || string.IsNullOrEmpty(value))
        {
            return null;
        }

        var separator = value.IndexOf('.', StringComparison.Ordinal);
        if (separator <= 0 || !Guid.TryParse(value.AsSpan(0, separator), out var id) || id != attemptId)
        {
            return null;
        }

        var token = value[(separator + 1)..];
        return token.Length is > 0 and <= 128 ? token : null;
    }

    private static CookieOptions Options(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/",
        Expires = expires,
        IsEssential = true,
    };
}
