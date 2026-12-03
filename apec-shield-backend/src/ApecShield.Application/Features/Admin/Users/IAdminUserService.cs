using ApecShield.Application.Common.Paging;
using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Admin.Users;

/// <summary>Account administration (Admin only). Admins cannot be created or promoted here.</summary>
public interface IAdminUserService
{
    Task<PagedResult<AdminUserDto>> ListAsync(UserListQuery query, CancellationToken cancellationToken);

    Task<Result<AdminUserDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<UserNameSuggestionResponse> SuggestUserNameAsync(string fullName, CancellationToken cancellationToken);

    Task<Result<CreatedUserResponse>> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken);

    Task<Result<AdminUserDto>> UpdateAsync(Guid id, UpdateUserRequest request, CancellationToken cancellationToken);

    Task<Result> SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken);

    Task<Result<ResetPasswordResponse>> ResetPasswordAsync(Guid id, CancellationToken cancellationToken);

    Task<Result> UnlockAsync(Guid id, CancellationToken cancellationToken);

    Task<Result> ResetMfaAsync(Guid id, ReasonRequest request, CancellationToken cancellationToken);
}
