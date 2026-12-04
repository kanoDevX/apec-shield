using ApecShield.Domain.Bank;

namespace ApecShield.Application.Features.Bank;

/// <summary>Grants (or changes) another teacher's access to a category and its subtree.</summary>
public sealed record ShareCategoryRequest(Guid TeacherId, BankShareRole Role);
