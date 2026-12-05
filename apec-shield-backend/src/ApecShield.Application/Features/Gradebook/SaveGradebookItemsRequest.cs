namespace ApecShield.Application.Features.Gradebook;

/// <summary>
/// Replaces the module's items (order = position). Items of tests no longer listed are removed with their publication.
/// <c>GradingScaleId</c>: the module's scale; <c>null</c> uses the default scale.
/// </summary>
public sealed record SaveGradebookItemsRequest(IReadOnlyList<GradebookItemRequest> Items, Guid? GradingScaleId = null);
