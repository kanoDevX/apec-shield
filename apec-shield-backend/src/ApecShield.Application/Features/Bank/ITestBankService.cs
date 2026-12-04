using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Questions;

namespace ApecShield.Application.Features.Bank;

/// <summary>The bridge between tests and the bank: copy in, copy out, update copies, random-draw rules.</summary>
public interface ITestBankService
{
    Task<Result<BankQuestionDto>> SaveToBankAsync(Guid testId, Guid questionId, SaveToBankRequest request,
        CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<TeacherQuestionDto>>> AddFromBankAsync(Guid testId, AddFromBankRequest request,
        CancellationToken cancellationToken);

    /// <summary>"Update to vN": replaces a bank copy with the current version (draft tests only).</summary>
    Task<Result<TeacherQuestionDto>> UpdateToCurrentAsync(Guid testId, Guid questionId, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<DrawRuleDto>>> DrawRulesAsync(Guid testId, CancellationToken cancellationToken);

    Task<Result<DrawRuleDto>> AddDrawRuleAsync(Guid testId, SaveDrawRuleRequest request, CancellationToken cancellationToken);

    Task<Result<DrawRuleDto>> UpdateDrawRuleAsync(Guid testId, Guid ruleId, SaveDrawRuleRequest request,
        CancellationToken cancellationToken);

    Task<Result> RemoveDrawRuleAsync(Guid testId, Guid ruleId, CancellationToken cancellationToken);
}
