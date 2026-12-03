using ApecShield.Application.Common.Abstractions;

namespace ApecShield.Infrastructure.Content;

/// <summary>The signed-in teacher whose content is being managed.</summary>
internal static class TeacherScope
{
    public static Guid RequiredUserId(this ICurrentUser currentUser) =>
        currentUser.UserId ?? throw new InvalidOperationException("Content services require an authenticated user.");
}
