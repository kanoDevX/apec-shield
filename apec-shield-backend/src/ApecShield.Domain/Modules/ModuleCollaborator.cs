using ApecShield.Domain.Common;

namespace ApecShield.Domain.Modules;

/// <summary>A teacher who works on another teacher's module with a role (F15). Managed by the owner only.</summary>
public sealed class ModuleCollaborator : Entity, IAuditable
{
    private ModuleCollaborator()
    {
    }

    public Guid ModuleId { get; private set; }

    public Guid TeacherId { get; private set; }

    public ModuleRole Role { get; private set; }

    public Guid AddedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public static ModuleCollaborator Create(Module module, Guid teacherId, ModuleRole role, Guid addedBy)
    {
        ArgumentNullException.ThrowIfNull(module);
        Guard.NotEmpty(teacherId, "COLLABORATOR_TEACHER_REQUIRED");
        Guard.That(teacherId != module.OwnerTeacherId, "COLLABORATOR_IS_OWNER", "The owner cannot be added as a collaborator.");
        var collaborator = new ModuleCollaborator { ModuleId = module.Id, TeacherId = teacherId, AddedBy = addedBy };
        collaborator.ChangeRole(role);
        return collaborator;
    }

    public void ChangeRole(ModuleRole role)
    {
        Guard.That(Enum.IsDefined(role) && role != ModuleRole.Owner, "COLLABORATOR_ROLE_INVALID");
        Role = role;
    }
}
