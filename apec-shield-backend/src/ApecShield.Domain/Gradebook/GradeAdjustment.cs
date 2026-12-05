using ApecShield.Domain.Common;

namespace ApecShield.Domain.Gradebook;

/// <summary>A teacher's manual change of a student's module total (F11), always with a comment and always audited.</summary>
public sealed class GradeAdjustment : Entity, IAuditable
{
    private GradeAdjustment()
    {
        Comment = string.Empty;
    }

    public Guid ModuleId { get; private set; }

    public Guid StudentId { get; private set; }

    /// <summary>Replaces the weighted total; <c>null</c> keeps the computed total and leaves only the comment.</summary>
    public decimal? AdjustedPercent { get; private set; }

    public string Comment { get; private set; }

    public Guid AdjustedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public static GradeAdjustment Create(Guid moduleId, Guid studentId, decimal? adjustedPercent, string comment, Guid by)
    {
        var adjustment = new GradeAdjustment
        {
            ModuleId = Guard.NotEmpty(moduleId, "GRADEBOOK_MODULE_REQUIRED"),
            StudentId = Guard.NotEmpty(studentId, "STUDENT_ID_REQUIRED"),
        };
        adjustment.Set(adjustedPercent, comment, by);
        return adjustment;
    }

    public void Set(decimal? adjustedPercent, string comment, Guid by)
    {
        Guard.That(adjustedPercent is null or (>= 0 and <= 100), "GRADEBOOK_ADJUSTMENT_INVALID", "A percentage is between 0 and 100.");
        AdjustedPercent = adjustedPercent is { } value ? decimal.Round(value, 2) : null;
        Comment = Guard.NotBlank(comment, "GRADEBOOK_COMMENT_REQUIRED", DomainLimits.AdjustmentComment);
        AdjustedBy = Guard.NotEmpty(by, "GRADEBOOK_ACTOR_REQUIRED");
    }
}
