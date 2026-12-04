using ApecShield.Domain.Bank;

namespace ApecShield.Infrastructure.Bank;

/// <summary>
/// Who may see and change what in the question bank (spec BE10 §1). Every bank query starts here, so a category
/// or question that is neither the caller's nor shared with them behaves like a missing one (404). Row-level
/// security (<c>RowLevelSecurityV3</c>) enforces the same rule in SQL Server.
/// <list type="bullet">
/// <item>Owner: everything, including category management and sharing.</item>
/// <item>Editor share: read and add/edit questions in the shared subtree.</item>
/// <item>Viewer share: read, add to own tests, use in draw rules.</item>
/// </list>
/// </summary>
internal interface IBankAccessPolicy
{
    Guid TeacherId { get; }

    /// <summary>Categories the caller owns.</summary>
    IQueryable<QuestionBankCategory> OwnedCategories();

    /// <summary>Owned categories and categories inside a subtree shared with the caller.</summary>
    IQueryable<QuestionBankCategory> ReadableCategories();

    /// <summary>Owned categories and categories inside a subtree shared with the caller as Editor.</summary>
    IQueryable<QuestionBankCategory> EditableCategories();

    IQueryable<BankQuestion> ReadableQuestions();

    IQueryable<BankQuestion> EditableQuestions();

    /// <summary>Versions of readable questions.</summary>
    IQueryable<BankQuestionVersion> ReadableVersions();

    /// <summary>The readable categories of the subtree rooted at <paramref name="root"/> (or just the root).</summary>
    IQueryable<QuestionBankCategory> Subtree(QuestionBankCategory root, bool includeSubcategories);
}
