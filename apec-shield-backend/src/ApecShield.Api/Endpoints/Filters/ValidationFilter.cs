using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Common.Results;
using FluentValidation;

namespace ApecShield.Api.Endpoints.Filters;

/// <summary>Validates the <typeparamref name="T"/> argument with its FluentValidation validator.</summary>
internal sealed class ValidationFilter<T>(IValidator<T> validator) : IEndpointFilter
{
    public const string ErrorCode = "VALIDATION_FAILED";

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        if (context.Arguments.OfType<T>().FirstOrDefault() is not { } argument)
        {
            return Error.Validation(ErrorCode, [new FieldError("body", "REQUIRED")]).ToProblem();
        }

        var result = await validator.ValidateAsync(argument, context.HttpContext.RequestAborted);
        if (result.IsValid)
        {
            return await next(context);
        }

        var fields = result.Errors
            .Select(e => new FieldError(ValidationCodes.FieldPath(e.PropertyName), ValidationCodes.Normalize(e.ErrorCode),
                // A formula problem carries the character position (BE11) for the teacher's editor.
                e.CustomState is int position ? new Dictionary<string, int>(StringComparer.Ordinal) { ["position"] = position } : null))
            .Distinct()
            .ToList();
        return Error.Validation(ErrorCode, fields).ToProblem();
    }
}
