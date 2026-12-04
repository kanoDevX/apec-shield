using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Bank;

internal static class TagRules
{
    /// <summary>At most <see cref="DomainLimits.MaxTagsPerQuestion"/> non-empty tags of limited length (the domain normalises them).</summary>
    public static IRuleBuilderOptions<T, IReadOnlyList<string>?> ValidTags<T>(this IRuleBuilder<T, IReadOnlyList<string>?> rule) =>
        rule.Must(tags => tags is null || (tags.Count <= DomainLimits.MaxTagsPerQuestion
                && tags.All(t => !string.IsNullOrWhiteSpace(t) && t.Trim().Length <= DomainLimits.Tag)))
            .WithErrorCode("TAGS_INVALID");
}
