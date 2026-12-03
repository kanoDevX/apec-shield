using ApecShield.Application.Common.Results;
using Microsoft.AspNetCore.Http.HttpResults;

namespace ApecShield.Api.ErrorHandling;

/// <summary>Maps application <see cref="Result"/> values to HTTP responses.</summary>
internal static class ResultHttpExtensions
{
    public static IResult ToProblem(this Error error)
    {
        ArgumentNullException.ThrowIfNull(error);

        var status = error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.TooManyRequests => StatusCodes.Status429TooManyRequests,
            _ => StatusCodes.Status400BadRequest,
        };

        var extensions = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            [ProblemDetailsSetup.CodeKey] = error.Code,
        };

        if (error.FieldErrors is { Count: > 0 } fields)
        {
            extensions[ProblemDetailsSetup.ErrorsKey] = fields;
        }

        return TypedResults.Problem(statusCode: status, detail: error.Detail, extensions: extensions);
    }

    /// <summary>200 with the value, or the mapped problem.</summary>
    public static IResult ToHttp<T>(this Result<T> result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.IsSuccess ? TypedResults.Ok(result.Value) : result.Error.ToProblem();
    }

    /// <summary>204, or the mapped problem.</summary>
    public static IResult ToHttp(this Result result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.IsSuccess ? TypedResults.NoContent() : result.Error.ToProblem();
    }

    /// <summary>Problem for routes that do not exist under <c>/api</c>.</summary>
    public static ProblemHttpResult NotFoundProblem() =>
        TypedResults.Problem(
            statusCode: StatusCodes.Status404NotFound,
            extensions: new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                [ProblemDetailsSetup.CodeKey] = ErrorCodes.NotFound,
            });
}
