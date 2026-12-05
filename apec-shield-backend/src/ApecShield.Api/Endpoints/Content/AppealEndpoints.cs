using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Common.Access;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Appeals;
using ApecShield.Domain.Appeals;
using ApecShield.Domain.Modules;

namespace ApecShield.Api.Endpoints.Content;

/// <summary>Teacher side of appeals (F13): list per test (ViewResults), resolve and accept-for-all (Grade).</summary>
internal static class AppealEndpoints
{
    private const string StatusInvalid = "APPEAL_QUERY_INVALID";

    public static void MapAppealEndpoints(this RouteGroupBuilder teacher)
    {
        var tests = teacher.MapGroup("/tests/{id:guid}/appeals").WithTags("Appeals")
            .RequireModule(ModuleResource.Test, "id", ModulePermission.ViewResults, ModulePermission.Grade);

        tests.MapGet("/", async (Guid id, string? status, IAppealService service, CancellationToken ct) =>
        {
            AppealStatus? parsed = null;
            if (status is not null)
            {
                if (!Enum.TryParse<AppealStatus>(status, ignoreCase: true, out var value) || !Enum.IsDefined(value))
                {
                    return Error.Validation(StatusInvalid, [new FieldError("status", "UNKNOWN_VALUE")]).ToProblem();
                }

                parsed = value;
            }

            return (await service.ListAsync(id, parsed, ct)).ToHttp();
        });

        tests.MapPost("/accept-for-all", async (Guid id, AcceptForAllRequest request, IAppealService service, CancellationToken ct) =>
                (await service.AcceptForAllAsync(id, request, ct)).ToHttp())
            .Validate<AcceptForAllRequest>();

        teacher.MapPost("/appeals/{id:guid}/resolve", async (Guid id, ResolveAppealRequest request, IAppealService service,
                CancellationToken ct) => (await service.ResolveAsync(id, request, ct)).ToHttp())
            .WithTags("Appeals")
            .RequireModule(ModuleResource.Appeal, "id", ModulePermission.Grade, ModulePermission.Grade)
            .Validate<ResolveAppealRequest>();
    }
}
