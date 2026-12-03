namespace ApecShield.Application.Features.Modules;

/// <summary>What happened on delete: modules with tests are archived instead of removed.</summary>
public enum ModuleDeletion
{
    Deleted = 0,
    Archived = 1,
}
