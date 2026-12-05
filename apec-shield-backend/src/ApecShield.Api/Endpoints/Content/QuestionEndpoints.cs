using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Features.Questions;

namespace ApecShield.Api.Endpoints.Content;

internal static class QuestionEndpoints
{
    public static void MapQuestionEndpoints(this RouteGroupBuilder teacher)
    {
        // BE11: try a calculated definition before saving it (no test needed, nothing stored).
        teacher.MapPost("/questions/calculated/preview", (CalculatedPreviewRequest request, ICalculatedPreviewService service) =>
                service.Preview(request).ToHttp())
            .WithTags("Questions")
            .Validate<CalculatedPreviewRequest>();

        var questions = teacher.MapGroup("/tests/{testId:guid}/questions").WithTags("Questions").TestContent("testId");

        questions.MapGet("/", async (Guid testId, IQuestionService service, CancellationToken ct) =>
            (await service.ListAsync(testId, ct)).ToHttp());

        questions.MapPost("/", async (Guid testId, SaveQuestionRequest request, IQuestionService service, CancellationToken ct) =>
            {
                var result = await service.CreateAsync(testId, request, ct);
                return result.IsSuccess
                    ? TypedResults.Created($"/api/v1/tests/{testId}/questions/{result.Value.Id}", result.Value)
                    : result.Error.ToProblem();
            })
            .Validate<SaveQuestionRequest>();

        questions.MapPut("/reorder", async (Guid testId, ReorderQuestionsRequest request, IQuestionService service,
                CancellationToken ct) => (await service.ReorderAsync(testId, request, ct)).ToHttp())
            .Validate<ReorderQuestionsRequest>();

        questions.MapPost("/bulk", async (Guid testId, BulkQuestionsRequest request, IQuestionService service,
                CancellationToken ct) => (await service.BulkInsertAsync(testId, request, ct)).ToHttp())
            .Validate<BulkQuestionsRequest>();

        questions.MapGet("/{questionId:guid}", async (Guid testId, Guid questionId, IQuestionService service, CancellationToken ct) =>
            (await service.GetAsync(testId, questionId, ct)).ToHttp());

        questions.MapPut("/{questionId:guid}", async (Guid testId, Guid questionId, SaveQuestionRequest request,
                IQuestionService service, CancellationToken ct) => (await service.UpdateAsync(testId, questionId, request, ct)).ToHttp())
            .Validate<SaveQuestionRequest>();

        questions.MapDelete("/{questionId:guid}", async (Guid testId, Guid questionId, IQuestionService service, CancellationToken ct) =>
            (await service.DeleteAsync(testId, questionId, ct)).ToHttp());
    }
}
