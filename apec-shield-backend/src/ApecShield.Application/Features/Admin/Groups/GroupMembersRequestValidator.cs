using FluentValidation;

namespace ApecShield.Application.Features.Admin.Groups;

internal sealed class GroupMembersRequestValidator : AbstractValidator<GroupMembersRequest>
{
    public GroupMembersRequestValidator()
    {
        RuleFor(r => r.StudentIds).NotEmpty().Must(ids => ids.Count <= 500).WithErrorCode("TOO_MANY_STUDENTS");
    }
}
