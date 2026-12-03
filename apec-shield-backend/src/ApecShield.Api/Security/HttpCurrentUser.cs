using System.Security.Claims;
using ApecShield.Application.Common.Abstractions;

namespace ApecShield.Api.Security;

/// <summary><see cref="ICurrentUser"/> backed by the claims of the current HTTP request.</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public const string LanguageClaim = "lang";
    private const string DefaultLanguage = "en";

    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public Guid? UserId
    {
        get
        {
            var raw = Principal?.FindFirstValue(ClaimTypes.NameIdentifier) ?? Principal?.FindFirstValue("sub");
            return Guid.TryParse(raw, out var id) ? id : null;
        }
    }

    public string? Role => IsAuthenticated ? Principal?.FindFirstValue(ClaimTypes.Role) : null;

    public string Language => Principal?.FindFirstValue(LanguageClaim) ?? DefaultLanguage;
}
