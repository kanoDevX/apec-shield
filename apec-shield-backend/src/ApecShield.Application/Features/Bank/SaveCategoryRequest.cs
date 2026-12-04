namespace ApecShield.Application.Features.Bank;

/// <summary>Create a category (under <see cref="ParentId"/>, or as a root) or rename one (parent is ignored).</summary>
public sealed record SaveCategoryRequest(string Name, Guid? ParentId = null, string? RowVersion = null);
