namespace ApecShield.Application.Common.Results;

/// <summary>Error categories understood by the API layer.</summary>
public enum ErrorType
{
    Validation = 0,
    NotFound = 1,
    Conflict = 2,
    Forbidden = 3,
    Unauthorized = 4,
    TooManyRequests = 5,
}
