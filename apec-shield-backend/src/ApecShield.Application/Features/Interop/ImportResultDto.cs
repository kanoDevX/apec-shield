namespace ApecShield.Application.Features.Interop;

/// <summary>The confirmed import: Ok and converted items were saved in one transaction; unsupported ones were skipped.</summary>
public sealed record ImportResultDto(int Imported, int Skipped, int CategoriesCreated, IReadOnlyList<Guid> QuestionIds);
