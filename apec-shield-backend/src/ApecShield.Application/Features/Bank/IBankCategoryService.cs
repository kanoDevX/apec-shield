using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Bank;

/// <summary>The category tree of the caller's bank and of banks shared with them; sharing is owner-only.</summary>
public interface IBankCategoryService
{
    Task<IReadOnlyList<BankCategoryDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<BankCategoryDto>> CreateAsync(SaveCategoryRequest request, CancellationToken cancellationToken);

    Task<Result<BankCategoryDto>> RenameAsync(Guid id, SaveCategoryRequest request, CancellationToken cancellationToken);

    Task<Result<BankCategoryDto>> MoveAsync(Guid id, MoveCategoryRequest request, CancellationToken cancellationToken);

    /// <summary>Only empty categories (no subcategories, questions or draw rules) can be deleted.</summary>
    Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<BankShareDto>>> SharesAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<BankShareDto>> ShareAsync(Guid id, ShareCategoryRequest request, CancellationToken cancellationToken);

    Task<Result> UnshareAsync(Guid id, Guid teacherId, CancellationToken cancellationToken);

    Task<IReadOnlyList<TeacherLookupDto>> TeachersAsync(string? search, CancellationToken cancellationToken);
}
