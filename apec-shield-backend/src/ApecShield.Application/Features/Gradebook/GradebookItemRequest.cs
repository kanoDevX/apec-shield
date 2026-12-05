using ApecShield.Domain.Gradebook;

namespace ApecShield.Application.Features.Gradebook;

public sealed record GradebookItemRequest(Guid TestId, decimal Weight, GradeAggregation Aggregation = GradeAggregation.Best);
