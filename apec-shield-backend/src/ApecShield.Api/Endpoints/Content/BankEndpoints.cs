using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Features.Bank;

namespace ApecShield.Api.Endpoints.Content;

/// <summary>Question bank (BE10): categories, sharing, questions with versions, search and statistics.</summary>
internal static class BankEndpoints
{
    public static void MapBankEndpoints(this RouteGroupBuilder teacher)
    {
        var bank = teacher.MapGroup("/bank").WithTags("Question bank");
        bank.MapCategoryEndpoints();
        bank.MapBankQuestionEndpoints();
        bank.MapBankInteropEndpoints();
    }

    private static void MapCategoryEndpoints(this RouteGroupBuilder bank)
    {
        var categories = bank.MapGroup("/categories");

        categories.MapGet("/", async (IBankCategoryService service, CancellationToken ct) => TypedResults.Ok(await service.ListAsync(ct)));

        categories.MapPost("/", async (SaveCategoryRequest request, IBankCategoryService service, CancellationToken ct) =>
            {
                var result = await service.CreateAsync(request, ct);
                return result.IsSuccess
                    ? TypedResults.Created($"/api/v1/bank/categories/{result.Value.Id}", result.Value)
                    : result.Error.ToProblem();
            })
            .Validate<SaveCategoryRequest>();

        categories.MapPut("/{id:guid}", async (Guid id, SaveCategoryRequest request, IBankCategoryService service, CancellationToken ct) =>
                (await service.RenameAsync(id, request, ct)).ToHttp())
            .Validate<SaveCategoryRequest>();

        categories.MapPost("/{id:guid}/move", async (Guid id, MoveCategoryRequest request, IBankCategoryService service,
            CancellationToken ct) => (await service.MoveAsync(id, request, ct)).ToHttp());

        categories.MapDelete("/{id:guid}", async (Guid id, IBankCategoryService service, CancellationToken ct) =>
            (await service.DeleteAsync(id, ct)).ToHttp());

        categories.MapGet("/{id:guid}/shares", async (Guid id, IBankCategoryService service, CancellationToken ct) =>
            (await service.SharesAsync(id, ct)).ToHttp());

        categories.MapPut("/{id:guid}/shares", async (Guid id, ShareCategoryRequest request, IBankCategoryService service,
                CancellationToken ct) => (await service.ShareAsync(id, request, ct)).ToHttp())
            .Validate<ShareCategoryRequest>();

        categories.MapDelete("/{id:guid}/shares/{teacherId:guid}", async (Guid id, Guid teacherId, IBankCategoryService service,
            CancellationToken ct) => (await service.UnshareAsync(id, teacherId, ct)).ToHttp());

        bank.MapGet("/teachers", async (string? search, IBankCategoryService service, CancellationToken ct) =>
            TypedResults.Ok(await service.TeachersAsync(search, ct)));
    }

    private static void MapBankQuestionEndpoints(this RouteGroupBuilder bank)
    {
        var questions = bank.MapGroup("/questions");

        questions.MapPost("/search", async (BankSearchRequest request, IBankQuestionService service, CancellationToken ct) =>
                (await service.SearchAsync(request, ct)).ToHttp())
            .Validate<BankSearchRequest>();

        questions.MapPost("/", async (SaveBankQuestionRequest request, IBankQuestionService service, CancellationToken ct) =>
            {
                var result = await service.CreateAsync(request, ct);
                return result.IsSuccess
                    ? TypedResults.Created($"/api/v1/bank/questions/{result.Value.Id}", result.Value)
                    : result.Error.ToProblem();
            })
            .Validate<SaveBankQuestionRequest>();

        questions.MapPost("/bulk", async (BulkBankRequest request, IBankQuestionService service, CancellationToken ct) =>
                (await service.BulkAsync(request, ct)).ToHttp())
            .Validate<BulkBankRequest>();

        questions.MapGet("/{id:guid}", async (Guid id, IBankQuestionService service, CancellationToken ct) =>
            (await service.GetAsync(id, ct)).ToHttp());

        questions.MapPut("/{id:guid}", async (Guid id, SaveBankQuestionRequest request, IBankQuestionService service,
                CancellationToken ct) => (await service.UpdateAsync(id, request, ct)).ToHttp())
            .Validate<SaveBankQuestionRequest>();

        // Versions are immutable and tests reference them, so "delete" archives.
        questions.MapDelete("/{id:guid}", async (Guid id, IBankQuestionService service, CancellationToken ct) =>
            (await service.ArchiveAsync(id, ct)).ToHttp());

        questions.MapGet("/{id:guid}/versions", async (Guid id, IBankQuestionService service, CancellationToken ct) =>
            (await service.VersionsAsync(id, ct)).ToHttp());

        questions.MapGet("/{id:guid}/versions/{versionNo:int}", async (Guid id, int versionNo, IBankQuestionService service,
            CancellationToken ct) => (await service.VersionAsync(id, versionNo, ct)).ToHttp());

        questions.MapGet("/{id:guid}/diff", async (Guid id, int? from, int? to, IBankQuestionService service, CancellationToken ct) =>
            (await service.DiffAsync(id, from, to, ct)).ToHttp());

        questions.MapGet("/{id:guid}/usage", async (Guid id, IBankQuestionService service, CancellationToken ct) =>
            (await service.UsageAsync(id, ct)).ToHttp());
    }
}
