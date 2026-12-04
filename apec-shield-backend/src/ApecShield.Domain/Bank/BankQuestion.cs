using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;

namespace ApecShield.Domain.Bank;

/// <summary>
/// A question of a teacher's bank. Its content lives in immutable <see cref="BankQuestionVersion"/> rows;
/// this row points at the current one and carries what search and filters need (type, difficulty, plain
/// search text, tags). The owner is the owner of the category, so access always follows the category.
/// </summary>
public sealed class BankQuestion : Entity, IAuditable
{
    private readonly List<BankQuestionTag> _tags = [];

    private BankQuestion()
    {
        SearchText = string.Empty;
    }

    public Guid CategoryId { get; private set; }

    public Guid OwnerTeacherId { get; private set; }

    public Guid CurrentVersionId { get; private set; }

    public int CurrentVersionNo { get; private set; }

    public QuestionType Type { get; private set; }

    public Difficulty Difficulty { get; private set; }

    /// <summary>Lower-case plain text of the current version (question, options, explanation) for search.</summary>
    public string SearchText { get; private set; }

    public QuestionSource Source { get; private set; }

    public bool IsArchived { get; private set; }

    public Guid CreatedByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyList<BankQuestionTag> Tags => _tags.AsReadOnly();

    /// <summary>Creates the question with version 1. Both rows must be added to the context.</summary>
    public static (BankQuestion Question, BankQuestionVersion Version) Create(QuestionBankCategory category, QuestionContent content,
        string searchText, IEnumerable<string>? tags, Guid authorId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(category);
        ArgumentNullException.ThrowIfNull(content);
        var question = new BankQuestion
        {
            Id = Guid.CreateVersion7(),
            CategoryId = category.Id,
            OwnerTeacherId = category.OwnerTeacherId,
            Source = content.Source,
            CreatedByUserId = Guard.NotEmpty(authorId, "BANK_AUTHOR_REQUIRED"),
        };
        var version = BankQuestionVersion.Create(question.Id, 1, content, authorId, now);
        question.Point(version, searchText);
        question.SetTags(tags);
        return (question, version);
    }

    /// <summary>
    /// Adds version N+1 and makes it current; returns <c>null</c> when the content is unchanged.
    /// <paramref name="current"/> must be the current version.
    /// </summary>
    public BankQuestionVersion? Revise(BankQuestionVersion current, QuestionContent content, string searchText, Guid authorId,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(current);
        Guard.That(current.Id == CurrentVersionId, "BANK_VERSION_NOT_CURRENT", kind: DomainErrorKind.Conflict);
        Guard.That(!IsArchived, "BANK_QUESTION_ARCHIVED", "Restore the question before editing it.", DomainErrorKind.Conflict);
        if (current.HasSameContent(content))
        {
            return null;
        }

        var version = BankQuestionVersion.Create(Id, CurrentVersionNo + 1, content, authorId, now);
        Point(version, searchText);
        return version;
    }

    public void SetTags(IEnumerable<string>? tags)
    {
        var normalized = BankQuestionTag.NormalizeAll(tags);
        _tags.RemoveAll(t => !normalized.Contains(t.Value, StringComparer.Ordinal));
        foreach (var tag in normalized.Where(n => _tags.TrueForAll(t => !string.Equals(t.Value, n, StringComparison.Ordinal))))
        {
            _tags.Add(new BankQuestionTag(tag));
        }
    }

    public void AddTags(IEnumerable<string> tags) => SetTags(_tags.Select(t => t.Value).Concat(tags ?? []));

    /// <summary>Moves the question to another category of the same bank (owner).</summary>
    public void MoveTo(QuestionBankCategory category)
    {
        ArgumentNullException.ThrowIfNull(category);
        Guard.That(category.OwnerTeacherId == OwnerTeacherId, "BANK_MOVE_ACROSS_OWNERS",
            "Questions move only within the same teacher's bank.");
        CategoryId = category.Id;
    }

    public void Archive() => IsArchived = true;

    public void Restore() => IsArchived = false;

    private void Point(BankQuestionVersion version, string searchText)
    {
        CurrentVersionId = version.Id;
        CurrentVersionNo = version.VersionNo;
        Type = version.Type;
        Difficulty = version.Difficulty;
        var text = (searchText ?? string.Empty).Trim().ToLowerInvariant();
        SearchText = text.Length > DomainLimits.SearchText ? text[..DomainLimits.SearchText] : text;
    }
}
