namespace ApecShield.Application.Common.Abstractions;

/// <summary>
/// The authenticated caller of the current request (or the system for background work).
/// </summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    /// <summary>User id, or <see langword="null"/> for anonymous requests.</summary>
    Guid? UserId { get; }

    /// <summary>One of <see cref="Roles"/>, or <see langword="null"/> for anonymous requests.</summary>
    string? Role { get; }

    /// <summary>UI language of the caller: <c>en</c>, <c>ru</c> or <c>kk</c>.</summary>
    string Language { get; }
}
