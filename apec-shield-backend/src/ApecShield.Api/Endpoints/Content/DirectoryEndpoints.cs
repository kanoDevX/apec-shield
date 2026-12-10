using ApecShield.Application.Features.Modules;

namespace ApecShield.Api.Endpoints.Content;

/// <summary>Read-only student and group lists for building access lists.</summary>
internal static class DirectoryEndpoints
{
    public static void MapDirectoryEndpoints(this RouteGroupBuilder teacher)
    {
        teacher.MapGet("/students/lookup", async (string? search, Guid? groupId, IStudentDirectory directory, CancellationToken ct) =>
            TypedResults.Ok(await directory.LookupAsync(search, groupId, ct))).WithTags("Directory");

        teacher.MapGet("/teachers/lookup", async (string? search, IStudentDirectory directory, CancellationToken ct) =>
            TypedResults.Ok(await directory.LookupTeachersAsync(search, ct))).WithTags("Directory");

        teacher.MapGet("/groups", async (IStudentDirectory directory, CancellationToken ct) =>
            TypedResults.Ok(await directory.GroupsAsync(ct))).WithTags("Directory");
    }
}
