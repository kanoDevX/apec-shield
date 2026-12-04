using ApecShield.Domain.Common;

namespace ApecShield.Domain.Bank;

/// <summary>
/// The owner of a category grants another teacher access to it and its whole subtree.
/// <see cref="CategoryPath"/> is a copy of the category path so the row-level security predicate can match
/// a subtree without a recursive query; it follows category moves.
/// </summary>
public sealed class BankShare : Entity, IAuditable
{
    private BankShare()
    {
        CategoryPath = string.Empty;
    }

    public Guid CategoryId { get; private set; }

    public Guid OwnerTeacherId { get; private set; }

    public Guid TeacherId { get; private set; }

    public BankShareRole Role { get; private set; }

    public string CategoryPath { get; private set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public static BankShare Create(QuestionBankCategory category, Guid teacherId, BankShareRole role)
    {
        ArgumentNullException.ThrowIfNull(category);
        Guard.NotEmpty(teacherId, "BANK_SHARE_TEACHER_REQUIRED");
        Guard.That(teacherId != category.OwnerTeacherId, "BANK_SHARE_SELF", "A category cannot be shared with its owner.");
        Guard.That(Enum.IsDefined(role), "BANK_SHARE_ROLE_INVALID");
        return new BankShare
        {
            CategoryId = category.Id,
            OwnerTeacherId = category.OwnerTeacherId,
            TeacherId = teacherId,
            Role = role,
            CategoryPath = category.Path,
        };
    }

    public void ChangeRole(BankShareRole role)
    {
        Guard.That(Enum.IsDefined(role), "BANK_SHARE_ROLE_INVALID");
        Role = role;
    }

    /// <summary>Follows a move of the shared category or one of its ancestors.</summary>
    public void Rebase(string oldPrefix, string newPrefix)
    {
        ArgumentNullException.ThrowIfNull(oldPrefix);
        ArgumentNullException.ThrowIfNull(newPrefix);
        if (CategoryPath.StartsWith(oldPrefix, StringComparison.Ordinal))
        {
            CategoryPath = newPrefix + CategoryPath[oldPrefix.Length..];
        }
    }
}
