using ApecShield.Api.Security;

namespace ApecShield.Api.Endpoints.Admin;

/// <summary><c>/api/v1/admin</c>: the Admin panel API. Admin role with a verified second factor only.</summary>
internal static class AdminEndpoints
{
    public static RouteGroupBuilder MapAdminEndpoints(this RouteGroupBuilder v1)
    {
        var admin = v1.MapGroup("/admin").WithTags("Admin").RequireAuthorization(AuthPolicies.AdminOnly);

        admin.MapAdminUserEndpoints();
        admin.MapBulkImportEndpoints();
        admin.MapAdminGroupEndpoints();
        admin.MapAdminNetworkEndpoints();
        admin.MapAdminOperationsEndpoints();
        admin.MapAdminAcademicEndpoints();
        admin.MapAdminPlatformEndpoints();

        return v1;
    }
}
