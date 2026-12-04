namespace ApecShield.Application.Features.Networks;

/// <summary>A named network (F08) with the number of tests restricted to it.</summary>
public sealed record NetworkDto(Guid Id, string Name, IReadOnlyList<string> Cidrs, int TestCount);
