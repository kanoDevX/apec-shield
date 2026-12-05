using ApecShield.Domain.Gradebook;
using ApecShield.Domain.Tests;

namespace ApecShield.Application.Features.Gradebook;

public sealed record GradebookItemDto(
    Guid TestId,
    string Title,
    TestKind Kind,
    decimal Weight,
    GradeAggregation Aggregation,
    int Position,
    DateTimeOffset? GradesPublishedAt);
