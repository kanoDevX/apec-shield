namespace ApecShield.Application.Features.Bank;

/// <summary>Moves a category with its subtree under <see cref="ParentId"/> (<c>null</c> = root).</summary>
public sealed record MoveCategoryRequest(Guid? ParentId);
