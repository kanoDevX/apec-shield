using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Gradebook;

internal sealed class SaveGradebookItemsRequestValidator : RequestValidator<SaveGradebookItemsRequest>
{
    public SaveGradebookItemsRequestValidator()
    {
        RuleFor(r => r.Items).NotNull().Must(i => i.Count <= DomainLimits.MaxGradebookItems).WithErrorCode("GRADEBOOK_ITEMS_LIMIT")
            .Must(i => i.Where(x => x is not null).Select(x => x.TestId).Distinct().Count() == i.Count)
            .WithErrorCode(GradebookErrors.ItemDuplicateCode);
        RuleForEach(r => r.Items).NotNull().ChildRules(item =>
        {
            item.RuleFor(i => i.TestId).NotEmpty();
            item.RuleFor(i => i.Weight).InclusiveBetween(0, 100).WithErrorCode("GRADEBOOK_WEIGHT_INVALID");
            item.RuleFor(i => i.Aggregation).IsInEnum();
        });
    }
}
