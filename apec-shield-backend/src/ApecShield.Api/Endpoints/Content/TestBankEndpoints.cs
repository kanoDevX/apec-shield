using ApecShield.Api.Endpoints.Filters;
using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Features.Bank;

namespace ApecShield.Api.Endpoints.Content;

/// <summary>Tests and the bank: save to bank, add from bank, update a copy to the current version, draw rules.</summary>
internal static class TestBankEndpoints
{
    public static void MapTestBankEndpoints(this RouteGroupBuilder teacher)
    {
        var questions = teacher.MapGroup("/tests/{testId:guid}/questions").WithTags("Questions").TestContent("testId");

        questions.MapPost("/from-bank", async (Guid testId, AddFromBankRequest request, ITestBankService service,
                CancellationToken ct) => (await service.AddFromBankAsync(testId, request, ct)).ToHttp())
            .Validate<AddFromBankRequest>();

        questions.MapPost("/{questionId:guid}/save-to-bank", async (Guid testId, Guid questionId, SaveToBankRequest request,
                ITestBankService service, CancellationToken ct) => (await service.SaveToBankAsync(testId, questionId, request, ct)).ToHttp())
            .Validate<SaveToBankRequest>();

        questions.MapPost("/{questionId:guid}/update-from-bank", async (Guid testId, Guid questionId, ITestBankService service,
            CancellationToken ct) => (await service.UpdateToCurrentAsync(testId, questionId, ct)).ToHttp());

        var rules = teacher.MapGroup("/tests/{testId:guid}/draw-rules").WithTags("Draw rules").TestContent("testId");

        rules.MapGet("/", async (Guid testId, ITestBankService service, CancellationToken ct) =>
            (await service.DrawRulesAsync(testId, ct)).ToHttp());

        rules.MapPost("/", async (Guid testId, SaveDrawRuleRequest request, ITestBankService service, CancellationToken ct) =>
                (await service.AddDrawRuleAsync(testId, request, ct)).ToHttp())
            .Validate<SaveDrawRuleRequest>();

        rules.MapPut("/{ruleId:guid}", async (Guid testId, Guid ruleId, SaveDrawRuleRequest request, ITestBankService service,
                CancellationToken ct) => (await service.UpdateDrawRuleAsync(testId, ruleId, request, ct)).ToHttp())
            .Validate<SaveDrawRuleRequest>();

        rules.MapDelete("/{ruleId:guid}", async (Guid testId, Guid ruleId, ITestBankService service, CancellationToken ct) =>
            (await service.RemoveDrawRuleAsync(testId, ruleId, ct)).ToHttp());
    }
}
