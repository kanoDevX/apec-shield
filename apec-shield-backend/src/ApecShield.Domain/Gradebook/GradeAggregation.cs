namespace ApecShield.Domain.Gradebook;

/// <summary>Which attempt of a test counts when a student took it more than once (F11).</summary>
public enum GradeAggregation
{
    Best = 0,
    Last = 1,
    Average = 2,
}
