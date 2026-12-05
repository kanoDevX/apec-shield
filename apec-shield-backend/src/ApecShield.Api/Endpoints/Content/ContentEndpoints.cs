using ApecShield.Api.Endpoints.Ai;
using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.Endpoints.Results;
using ApecShield.Api.Security;

namespace ApecShield.Api.Endpoints.Content;

/// <summary>Teacher content management (modules, tests, questions, question bank, images), results and AI features. Teacher role with MFA only.</summary>
internal static class ContentEndpoints
{
    public static RouteGroupBuilder MapContentEndpoints(this RouteGroupBuilder v1)
    {
        var teacher = v1.MapGroup(string.Empty).RequireAuthorization(AuthPolicies.TeacherOnly)
            .AddEndpointFilter<ModuleAccessFilter>();

        teacher.MapModuleEndpoints();
        teacher.MapTestEndpoints();
        teacher.MapSessionEndpoints();
        teacher.MapQuestionEndpoints();
        teacher.MapTestBankEndpoints();
        teacher.MapBankEndpoints();
        teacher.MapDirectoryEndpoints();
        teacher.MapResultEndpoints();
        teacher.MapGradebookEndpoints();
        teacher.MapAppealEndpoints();
        teacher.MapDocumentEndpoints();
        teacher.MapAiEndpoints();
        v1.MapFileEndpoints();

        return v1;
    }
}
