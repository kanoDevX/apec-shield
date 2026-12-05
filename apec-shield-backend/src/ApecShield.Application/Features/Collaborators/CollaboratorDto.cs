using ApecShield.Domain.Modules;

namespace ApecShield.Application.Features.Collaborators;

public sealed record CollaboratorDto(Guid TeacherId, string FullName, string UserName, ModuleRole Role, DateTimeOffset AddedAt);
