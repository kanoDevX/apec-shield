using FluentValidation;

namespace ApecShield.Application.Common.Validation;

/// <summary>
/// Base of every request validator. A rule stops at its first failing check, so a missing value reported by
/// <c>NotEmpty</c>/<c>NotNull</c> never reaches the checks after it that dereference it: a request body such as
/// <c>{}</c> is a 400 with field errors, never a 500 (found by the generated IDOR sweep, backend prompt 08).
/// </summary>
public abstract class RequestValidator<T> : AbstractValidator<T>
{
    protected RequestValidator() => RuleLevelCascadeMode = CascadeMode.Stop;
}
