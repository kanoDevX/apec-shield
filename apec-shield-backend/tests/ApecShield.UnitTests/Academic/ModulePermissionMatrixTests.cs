using ApecShield.Domain.Modules;

namespace ApecShield.UnitTests.Academic;

public sealed class ModulePermissionMatrixTests
{
    [Theory]
    [InlineData(ModuleRole.Owner, "View,ViewResults,EditContent,Monitor,Grade,ManageModule,ManageCollaborators")]
    [InlineData(ModuleRole.Editor, "View,ViewResults,EditContent,Monitor")]
    [InlineData(ModuleRole.Grader, "View,ViewResults,Grade")]
    [InlineData(ModuleRole.Viewer, "View,ViewResults")]
    public void Role_HasExactlyItsPermissions(ModuleRole role, string expected)
    {
        var granted = Enum.GetValues<ModulePermission>().Where(p => ModulePermissions.Allows(role, p)).Select(p => p.ToString());
        string.Join(',', granted).ShouldBe(expected);
    }

    [Fact]
    public void AcceptanceCases_AreDenied()
    {
        ModulePermissions.Allows(ModuleRole.Grader, ModulePermission.EditContent).ShouldBeFalse();
        ModulePermissions.Allows(ModuleRole.Viewer, ModulePermission.Grade).ShouldBeFalse();
        ModulePermissions.Allows(ModuleRole.Editor, ModulePermission.ManageModule).ShouldBeFalse();
        ModulePermissions.Allows(ModuleRole.Editor, ModulePermission.ManageCollaborators).ShouldBeFalse();
    }

    [Fact]
    public void ModuleCollaborator_CannotBeOwnerRole()
    {
        Should.Throw<ApecShield.Domain.Common.DomainException>(() =>
            ModuleCollaborator.Create(Module.Create(Guid.NewGuid(), "Drilling", "DR-1", null, Guid.NewGuid()), Guid.NewGuid(),
                ModuleRole.Owner, Guid.NewGuid()));
    }
}
