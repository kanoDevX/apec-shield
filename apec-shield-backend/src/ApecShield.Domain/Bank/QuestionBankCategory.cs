using ApecShield.Domain.Common;

namespace ApecShield.Domain.Bank;

/// <summary>
/// A folder of a teacher's question bank. The tree is stored as a materialised <see cref="Path"/> of ids
/// (<c>/root/child/self/</c>, 32 hex digits each), so a subtree is one prefix match and depth is capped at
/// <see cref="DomainLimits.MaxCategoryDepth"/>.
/// </summary>
public sealed class QuestionBankCategory : Entity, IAuditable
{
    private QuestionBankCategory()
    {
        Name = string.Empty;
        Path = string.Empty;
    }

    public Guid OwnerTeacherId { get; private set; }

    public Guid? ParentId { get; private set; }

    public string Name { get; private set; }

    /// <summary>Ids from the root down to this category, each followed by <c>/</c>; starts with <c>/</c>.</summary>
    public string Path { get; private set; }

    /// <summary>1 for a root category.</summary>
    public int Depth { get; private set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public byte[] RowVersion { get; private set; } = [];

    public static QuestionBankCategory Create(Guid ownerTeacherId, string name, QuestionBankCategory? parent)
    {
        Guard.NotEmpty(ownerTeacherId, "BANK_CATEGORY_OWNER_REQUIRED");
        Guard.That(parent is null || parent.OwnerTeacherId == ownerTeacherId, "BANK_CATEGORY_PARENT_INVALID");
        Guard.That((parent?.Depth ?? 0) < DomainLimits.MaxCategoryDepth, "BANK_CATEGORY_TOO_DEEP",
            $"Categories nest at most {DomainLimits.MaxCategoryDepth} levels.");

        var category = new QuestionBankCategory
        {
            Id = Guid.CreateVersion7(),
            OwnerTeacherId = ownerTeacherId,
            ParentId = parent?.Id,
            Name = Guard.NotBlank(name, "BANK_CATEGORY_NAME_INVALID", DomainLimits.CategoryName),
            Depth = (parent?.Depth ?? 0) + 1,
        };
        category.Path = PathOf(parent, category.Id);
        return category;
    }

    public void Rename(string name) => Name = Guard.NotBlank(name, "BANK_CATEGORY_NAME_INVALID", DomainLimits.CategoryName);

    /// <summary>Whether <paramref name="other"/> is this category or lies below it.</summary>
    public bool Contains(QuestionBankCategory other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return other.Path.StartsWith(Path, StringComparison.Ordinal);
    }

    /// <summary>
    /// Moves this category under <paramref name="newParent"/> (<c>null</c> = root). <paramref name="subtreeHeight"/>
    /// is how many levels lie below this category; descendants are then moved with <see cref="Rebase"/>.
    /// Returns the old path prefix so the caller can rebase descendants and shares.
    /// </summary>
    public string MoveUnder(QuestionBankCategory? newParent, int subtreeHeight)
    {
        Guard.That(newParent is null || newParent.OwnerTeacherId == OwnerTeacherId, "BANK_CATEGORY_PARENT_INVALID");
        Guard.That(newParent is null || !Contains(newParent), "BANK_CATEGORY_CYCLE",
            "A category cannot move into itself or one of its subcategories.");
        var depth = (newParent?.Depth ?? 0) + 1;
        Guard.That(depth + subtreeHeight <= DomainLimits.MaxCategoryDepth, "BANK_CATEGORY_TOO_DEEP",
            $"Categories nest at most {DomainLimits.MaxCategoryDepth} levels.");

        var oldPath = Path;
        ParentId = newParent?.Id;
        Path = PathOf(newParent, Id);
        Depth = depth;
        return oldPath;
    }

    /// <summary>Follows a move of an ancestor: replaces the <paramref name="oldPrefix"/> of the path.</summary>
    public void Rebase(string oldPrefix, string newPrefix, int depthDelta)
    {
        ArgumentNullException.ThrowIfNull(oldPrefix);
        ArgumentNullException.ThrowIfNull(newPrefix);
        Guard.That(Path.StartsWith(oldPrefix, StringComparison.Ordinal), "BANK_CATEGORY_REBASE_INVALID");
        Path = newPrefix + Path[oldPrefix.Length..];
        Depth += depthDelta;
    }

    private static string PathOf(QuestionBankCategory? parent, Guid id) => (parent?.Path ?? "/") + id.ToString("N") + "/";
}
