using ApecShield.Domain.Modules;

namespace ApecShield.Application.Features.Collaborators;

public sealed record SaveCollaboratorRequest(Guid TeacherId, ModuleRole Role);
