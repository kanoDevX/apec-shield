using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Modules;
using FluentValidation;

namespace ApecShield.Application.Features.Collaborators;

internal sealed class SaveCollaboratorRequestValidator : RequestValidator<SaveCollaboratorRequest>
{
    public SaveCollaboratorRequestValidator()
    {
        RuleFor(r => r.TeacherId).NotEmpty();
        RuleFor(r => r.Role).Must(r => Enum.IsDefined(r) && r != ModuleRole.Owner).WithErrorCode("COLLABORATOR_ROLE_INVALID");
    }
}
