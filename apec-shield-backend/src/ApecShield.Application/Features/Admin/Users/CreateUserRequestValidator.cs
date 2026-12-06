using ApecShield.Application.Common.Validation;
using ApecShield.Application.Common;
using ApecShield.Application.Common.Abstractions;
using FluentValidation;

namespace ApecShield.Application.Features.Admin.Users;

internal sealed class CreateUserRequestValidator : RequestValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(r => r.Role).Must(role => role is Roles.Teacher or Roles.Student).WithErrorCode("ROLE_NOT_ALLOWED");
        RuleFor(r => r.FullName).NotEmpty().MaximumLength(Domain.Common.DomainLimits.FullName);
        RuleFor(r => r.UserName).Length(3, 64).Matches("^[a-z0-9._-]+$").WithErrorCode("USERNAME_FORMAT")
            .When(r => !string.IsNullOrEmpty(r.UserName));
        RuleFor(r => r.PreferredLanguage).Must(LanguageCodes.IsSupported).WithErrorCode("LANGUAGE_UNSUPPORTED");
        RuleFor(r => r.GroupId).Null().When(r => !string.Equals(r.Role, Roles.Student, StringComparison.Ordinal)).WithErrorCode("GROUP_ONLY_FOR_STUDENTS");
        RuleFor(r => r.IsMinor).Equal(false).When(r => !string.Equals(r.Role, Roles.Student, StringComparison.Ordinal))
            .WithErrorCode("MINOR_ONLY_FOR_STUDENTS");
    }
}
