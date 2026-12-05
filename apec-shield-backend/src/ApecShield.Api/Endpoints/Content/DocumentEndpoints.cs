using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Api.Security;
using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Common.Access;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Documents;
using ApecShield.Application.Features.Files;
using ApecShield.Domain.Modules;

namespace ApecShield.Api.Endpoints.Content;

/// <summary>
/// Official PDFs (F12). Generating a document only reads results (ViewResults), so the POSTs override the write
/// permission. The public QR check lives in <see cref="MapDocumentVerification"/>.
/// </summary>
internal static class DocumentEndpoints
{
    public static void MapDocumentEndpoints(this RouteGroupBuilder teacher)
    {
        teacher.MapPost("/tests/{id:guid}/documents/exam-record", async (Guid id, string? lang, ICurrentUser user, IDocumentService service,
                CancellationToken ct) => await IssueAsync(lang, user, language => service.ExamRecordSheetAsync(id, language, ct)))
            .RequireModule(ModuleResource.Test, "id", ModulePermission.ViewResults, ModulePermission.ViewResults)
            .Needs(ModulePermission.ViewResults).WithTags("Documents").RequireRateLimiting(RateLimiting.Export);

        teacher.MapPost("/modules/{id:guid}/documents/student-result/{studentId:guid}", async (Guid id, Guid studentId, Guid? testId,
                string? lang, ICurrentUser user, IDocumentService service, CancellationToken ct) =>
                await IssueAsync(lang, user, language => service.StudentResultSheetAsync(id, studentId, testId, language, ct)))
            .RequireModule(ModuleResource.Module, "id", ModulePermission.ViewResults, ModulePermission.ViewResults)
            .Needs(ModulePermission.ViewResults).WithTags("Documents").RequireRateLimiting(RateLimiting.Export);

        teacher.MapPost("/attempts/{id:guid}/documents/incident-report", async (Guid id, string? lang, ICurrentUser user,
                IDocumentService service, CancellationToken ct) =>
                await IssueAsync(lang, user, language => service.IncidentReportAsync(id, language, ct)))
            .RequireModule(ModuleResource.Attempt, "id", ModulePermission.ViewResults, ModulePermission.ViewResults)
            .Needs(ModulePermission.ViewResults).WithTags("Documents").RequireRateLimiting(RateLimiting.Export);

        teacher.MapGet("/documents/{id:guid}", async (Guid id, IDocumentService service, CancellationToken ct) =>
                File(await service.DownloadAsync(id, ct)))
            .RequireModule(ModuleResource.Document, "id", ModulePermission.ViewResults, ModulePermission.ViewResults)
            .WithTags("Documents");
    }

    /// <summary>
    /// <c>GET /api/v1/documents/verify/{docId}</c>: anonymous and rate-limited per client. Answers only whether the
    /// document is genuine, its type and issue date: no names, grades or other personal data.
    /// </summary>
    public static void MapDocumentVerification(this RouteGroupBuilder v1) =>
        v1.MapGet("/documents/verify/{docId:guid}", async (Guid docId, IDocumentService service, CancellationToken ct) =>
                TypedResults.Ok(await service.VerifyAsync(docId, ct)))
            .AllowAnonymous().RequireRateLimiting(RateLimiting.DocumentVerify).WithTags("Documents");

    private static async Task<IResult> IssueAsync(string? lang, ICurrentUser user, Func<string, Task<Result<FileDownload>>> issue)
    {
        if (!DocumentLanguage.TryResolve(lang, user.Language, out var language, out var error))
        {
            return error!.ToProblem();
        }

        return File(await issue(language));
    }

    private static IResult File(Result<FileDownload> result) => result.IsSuccess
        ? TypedResults.File(result.Value.Content, result.Value.ContentType, result.Value.DownloadName)
        : result.Error.ToProblem();
}
