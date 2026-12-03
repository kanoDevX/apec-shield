using ApecShield.Application.Common.Abstractions;
using ApecShield.Infrastructure.Identity;
using ApecShield.IntegrationTests.Auth;
using ApecShield.IntegrationTests.Infrastructure;

namespace ApecShield.IntegrationTests.Content;

/// <summary>Two teachers with full sessions and one student, on a dedicated database.</summary>
public sealed class ContentApiFixture : AuthApiFixture
{
    public ApiClient TeacherA { get; private set; } = null!;

    public ApiClient TeacherB { get; private set; } = null!;

    public AppUser Student { get; private set; } = null!;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        (_, TeacherA) = await CreateTeacherSessionAsync("teacher.a");
        (_, TeacherB) = await CreateTeacherSessionAsync("teacher.b");
        Student = await CreateUserAsync("content.student", Roles.Student);
    }

    public override async ValueTask DisposeAsync()
    {
        TeacherA.Dispose();
        TeacherB.Dispose();
        await base.DisposeAsync();
    }
}
