using System.Security.Claims;
using ApecShield.Application.Common.Abstractions;
using ApecShield.Infrastructure.Identity.Tokens;

namespace ApecShield.Api.Security;

/// <summary><see cref="ICurrentUser"/> backed by the access-token claims of the current HTTP request.</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public const string LanguageClaim = AuthClaims.Language;
    private const string DefaultLanguage = "en";

    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public Guid? UserId => IsAuthenticated ? Principal!.UserId() : null;

    public string? Role => IsAuthenticated ? Principal!.Role() : null;

    public string Language => Principal?.FindFirstValue(LanguageClaim) ?? DefaultLanguage;
}
