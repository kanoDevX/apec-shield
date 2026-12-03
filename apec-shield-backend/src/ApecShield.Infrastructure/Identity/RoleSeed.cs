using ApecShield.Application.Common.Abstractions;

namespace ApecShield.Infrastructure.Identity;

/// <summary>Fixed identifiers of the seeded roles (stable across environments and migrations).</summary>
public static class RoleSeed
{
    public static readonly Guid AdminId = new("8d2f1a40-0c1e-4b7a-9a51-3f0b6c2a0001");
    public static readonly Guid TeacherId = new("8d2f1a40-0c1e-4b7a-9a51-3f0b6c2a0002");
    public static readonly Guid StudentId = new("8d2f1a40-0c1e-4b7a-9a51-3f0b6c2a0003");

    public static IEnumerable<AppRole> All() =>
    [
        Create(AdminId, Roles.Admin, "5b0f7c1e-5d55-4a49-9c55-000000000001"),
        Create(TeacherId, Roles.Teacher, "5b0f7c1e-5d55-4a49-9c55-000000000002"),
        Create(StudentId, Roles.Student, "5b0f7c1e-5d55-4a49-9c55-000000000003"),
    ];

    private static AppRole Create(Guid id, string name, string stamp) => new(name)
    {
        Id = id,
        NormalizedName = name.ToUpperInvariant(),
        ConcurrencyStamp = stamp,
    };
}
