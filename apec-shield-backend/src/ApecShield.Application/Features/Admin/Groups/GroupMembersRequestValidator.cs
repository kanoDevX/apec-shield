using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Admin.Groups;

internal sealed class GroupMembersRequestValidator : RequestValidator<GroupMembersRequest>
{
    public GroupMembersRequestValidator()
    {
        RuleFor(r => r.StudentIds).NotEmpty().Must(ids => ids.Count <= 500).WithErrorCode("TOO_MANY_STUDENTS");
    }
}
