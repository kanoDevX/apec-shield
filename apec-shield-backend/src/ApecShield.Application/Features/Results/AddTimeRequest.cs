namespace ApecShield.Application.Features.Results;

/// <summary>Body of <c>POST /attempts/{id}/add-time</c> and <c>POST /tests/{id}/add-time-all</c>.</summary>
public sealed record AddTimeRequest(int Minutes, string Reason)
{
    public const int MaxMinutes = 120;
}
