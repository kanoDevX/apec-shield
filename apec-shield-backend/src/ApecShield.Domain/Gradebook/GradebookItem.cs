using ApecShield.Domain.Common;

namespace ApecShield.Domain.Gradebook;

/// <summary>
/// A test counted in a module's gradebook with a weight (F11). Students see an item's grades only after the
/// teacher publishes them (<see cref="GradesPublishedAt"/>).
/// </summary>
public sealed class GradebookItem : Entity, IAuditable
{
    private GradebookItem()
    {
    }

    public Guid ModuleId { get; private set; }

    public Guid TestId { get; private set; }

    /// <summary>0–100; the weights of a module must sum to 100 for the final grade.</summary>
    public decimal Weight { get; private set; }

    public GradeAggregation Aggregation { get; private set; }

    public int Position { get; private set; }

    public DateTimeOffset? GradesPublishedAt { get; private set; }

    public Guid? PublishedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public bool IsPublished => GradesPublishedAt is not null;

    public static GradebookItem Create(Guid moduleId, Guid testId, decimal weight, GradeAggregation aggregation, int position)
    {
        var item = new GradebookItem
        {
            ModuleId = Guard.NotEmpty(moduleId, "GRADEBOOK_MODULE_REQUIRED"),
            TestId = Guard.NotEmpty(testId, "GRADEBOOK_TEST_REQUIRED"),
        };
        item.Update(weight, aggregation, position);
        return item;
    }

    public void Update(decimal weight, GradeAggregation aggregation, int position)
    {
        Guard.That(weight is >= 0 and <= 100, "GRADEBOOK_WEIGHT_INVALID", "A weight is between 0 and 100.");
        Guard.That(Enum.IsDefined(aggregation), "GRADEBOOK_AGGREGATION_INVALID");
        Weight = decimal.Round(weight, 2);
        Aggregation = aggregation;
        Position = position;
    }

    public void Publish(DateTimeOffset now, Guid by)
    {
        GradesPublishedAt = now;
        PublishedBy = by;
    }

    public void Unpublish()
    {
        GradesPublishedAt = null;
        PublishedBy = null;
    }
}
