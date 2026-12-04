using ApecShield.Domain.Bank;

namespace ApecShield.Application.Features.Bank;

/// <summary>
/// A category visible to the caller: their own, or one inside a subtree shared with them (<see cref="SharedRole"/>
/// is then the caller's role and <see cref="OwnerName"/> the owner's name).
/// </summary>
public sealed record BankCategoryDto(
    Guid Id,
    Guid? ParentId,
    string Name,
    int Depth,
    bool IsOwner,
    BankShareRole? SharedRole,
    string? OwnerName,
    int QuestionCount,
    string RowVersion);
