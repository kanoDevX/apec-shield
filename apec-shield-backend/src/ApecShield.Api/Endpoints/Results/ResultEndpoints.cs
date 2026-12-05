using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Api.Security;
using ApecShield.Application.Common;
using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Common.Access;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Export;
using ApecShield.Application.Features.Monitoring;
using ApecShield.Application.Features.Results;
using ApecShield.Application.Features.Statistics;
using ApecShield.Domain.Modules;

namespace ApecShield.Api.Endpoints.Results;

/// <summary>
/// Teacher results, review, grading and live controls (teacher group: Teacher role with MFA). Every id
/// is checked against ownership; another teacher's test or attempt answers 404.
/// </summary>
internal static class ResultEndpoints
{
    private const string ExportQueryInvalid = "EXPORT_QUERY_INVALID";

    public static void MapResultEndpoints(this RouteGroupBuilder teacher)
    {
        var tests = teacher.MapGroup("/tests/{id:guid}").WithTags("Results").RequireModule(ModuleResource.Test, "id", ModulePermission.ViewResults, ModulePermission.Monitor);

        tests.MapGet("/attempts", async (Guid id, [AsParameters] TestResultsQuery query, ITeacherResultsService service,
            CancellationToken ct) => (await service.ListAsync(id, query, ct)).ToHttp());

        tests.MapPost("/regrade", async (Guid id, ITeacherResultsService service, CancellationToken ct) =>
            (await service.RegradeAsync(id, ct)).ToHttp()).Needs(ModulePermission.Grade);

        tests.MapGet("/live", async (Guid id, ILiveMonitorService service, CancellationToken ct) =>
            (await service.GetAsync(id, ct)).ToHttp()).Needs(ModulePermission.Monitor);

        tests.MapPost("/add-time-all", async (Guid id, AddTimeRequest request, IAttemptControlService service, CancellationToken ct) =>
                (await service.AddTimeAllAsync(id, request, ct)).ToHttp())
            .Validate<AddTimeRequest>();

        tests.MapGet("/statistics", async (Guid id, bool? includePractice, ITestStatisticsService service, CancellationToken ct) =>
            (await service.GetTestAsync(id, includePractice ?? false, ct)).ToHttp());

        tests.MapGet("/export", ExportAsync).RequireRateLimiting(RateLimiting.Export);

        teacher.MapGet("/modules/{id:guid}/statistics",
            async (Guid id, bool? includePractice, ITestStatisticsService service, CancellationToken ct) =>
                (await service.GetModuleAsync(id, includePractice ?? false, ct)).ToHttp()).WithTags("Results").RequireModule(ModuleResource.Module, "id", ModulePermission.ViewResults, ModulePermission.ViewResults);

        var attempts = teacher.MapGroup("/attempts/{id:guid}").WithTags("Results").RequireModule(ModuleResource.Attempt, "id", ModulePermission.ViewResults, ModulePermission.Monitor);

        attempts.MapGet("/", async (Guid id, ITeacherResultsService service, CancellationToken ct) =>
            (await service.GetAttemptAsync(id, ct)).ToHttp());

        attempts.MapPost("/grade", async (Guid id, GradeAttemptRequest request, ITeacherResultsService service, CancellationToken ct) =>
                (await service.GradeAsync(id, request, ct)).ToHttp())
            .Validate<GradeAttemptRequest>().Needs(ModulePermission.Grade);

        attempts.MapPut("/integrity-verdict", async (Guid id, IntegrityVerdictRequest request, ITeacherResultsService service,
                CancellationToken ct) => (await service.SetVerdictAsync(id, request, ct)).ToHttp())
            .Validate<IntegrityVerdictRequest>();

        attempts.MapPost("/restore", async (Guid id, RestoreAttemptRequest request, IAttemptControlService service,
                CancellationToken ct) => (await service.RestoreAsync(id, request, ct)).ToHttp())
            .Validate<RestoreAttemptRequest>();

        attempts.MapPost("/force-end", async (Guid id, TeacherActionRequest request, IAttemptControlService service,
                CancellationToken ct) => (await service.ForceEndAsync(id, request, ct)).ToHttp())
            .Validate<TeacherActionRequest>();

        attempts.MapPost("/add-time", async (Guid id, AddTimeRequest request, IAttemptControlService service, CancellationToken ct) =>
                (await service.AddTimeAsync(id, request, ct)).ToHttp())
            .Validate<AddTimeRequest>();
    }

    /// <summary><c>GET /tests/{id}/export?format=xlsx|csv&amp;lang=en|ru|kk</c> (language defaults to the teacher's UI language).</summary>
    private static async Task<IResult> ExportAsync(Guid id, string? format, string? lang, ICurrentUser user,
        IResultExportService export, CancellationToken ct)
    {
        ExportFormat parsed;
        if (string.IsNullOrEmpty(format) || string.Equals(format, "xlsx", StringComparison.OrdinalIgnoreCase))
        {
            parsed = ExportFormat.Xlsx;
        }
        else if (string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase))
        {
            parsed = ExportFormat.Csv;
        }
        else
        {
            return Error.Validation(ExportQueryInvalid, [new FieldError("format", "UNKNOWN_VALUE")]).ToProblem();
        }

        if (lang is not null && !LanguageCodes.IsSupported(lang))
        {
            return Error.Validation(ExportQueryInvalid, [new FieldError("lang", "UNKNOWN_VALUE")]).ToProblem();
        }

        var result = await export.ExportAsync(id, parsed, lang ?? user.Language, ct);
        return result.IsSuccess
            ? TypedResults.File(result.Value.Content, result.Value.ContentType, result.Value.DownloadName)
            : result.Error.ToProblem();
    }
}
