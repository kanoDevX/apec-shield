using ApecShield.Api.Endpoints.Results;
using ApecShield.Api.Security;

namespace ApecShield.Api.Endpoints.Content;

/// <summary>Teacher content management (modules, tests, questions, images) and results. Teacher role with MFA only.</summary>
internal static class ContentEndpoints
{
    public static RouteGroupBuilder MapContentEndpoints(this RouteGroupBuilder v1)
    {
        var teacher = v1.MapGroup(string.Empty).RequireAuthorization(AuthPolicies.TeacherOnly);

        teacher.MapModuleEndpoints();
        teacher.MapTestEndpoints();
        teacher.MapQuestionEndpoints();
        teacher.MapDirectoryEndpoints();
        teacher.MapResultEndpoints();
        v1.MapFileEndpoints();

        return v1;
    }
}
