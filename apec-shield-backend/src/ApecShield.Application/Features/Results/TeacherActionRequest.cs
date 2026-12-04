namespace ApecShield.Application.Features.Results;

/// <summary>Body of <c>POST /attempts/{id}/force-end</c>: the reason is kept in the audit log.</summary>
public sealed record TeacherActionRequest(string Reason)
{
    public const int MinReasonLength = 5;
    public const int MaxReasonLength = 500;
}
