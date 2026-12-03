using ApecShield.Application.Common.Abstractions;

namespace ApecShield.Infrastructure.Persistence.Security;

/// <summary>Maps the authenticated user (or the system scope) to session-context values.</summary>
internal sealed class CurrentUserSessionContextSource(ICurrentUser currentUser, SystemSessionScope systemScope)
    : IDbSessionContextSource
{
    private static readonly HashSet<string> KnownRoles =
        new([Roles.Admin, Roles.Teacher, Roles.Student], StringComparer.Ordinal);

    public DbSessionValues Current
    {
        get
        {
            if (systemScope.IsActive)
            {
                return new DbSessionValues(null, Roles.System);
            }

            if (!currentUser.IsAuthenticated || currentUser.UserId is null || currentUser.Role is null
                || !KnownRoles.Contains(currentUser.Role))
            {
                return DbSessionValues.Anonymous;
            }

            return new DbSessionValues(currentUser.UserId, currentUser.Role);
        }
    }
}
