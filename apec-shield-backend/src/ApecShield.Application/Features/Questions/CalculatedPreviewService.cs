using System.Security.Cryptography;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Common.Text;
using ApecShield.Domain.Questions.Calculated;

namespace ApecShield.Application.Features.Questions;

/// <summary>Draws sample values like an attempt would (CSPRNG) and computes their answers; nothing is stored.</summary>
internal sealed class CalculatedPreviewService(IRichTextSanitizer sanitizer) : ICalculatedPreviewService
{
    public Result<CalculatedPreviewDto> Preview(CalculatedPreviewRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var key = request.Definition ?? throw new ArgumentException("The definition is validated first.", nameof(request));
        var formula = key.Compile();
        var text = string.IsNullOrWhiteSpace(request.Text) ? null : sanitizer.Sanitize(request.Text);
        var samples = new List<CalculatedSampleDto>(request.Samples);
        for (var i = 0; i < request.Samples; i++)
        {
            if (CalculatedSampler.TrySample(key, formula, RandomNumberGenerator.GetInt32) is not { } variant)
            {
                return Error.Validation(FormulaErrors.Unstable, [new FieldError("definition.formula", FormulaErrors.Unstable)]);
            }

            samples.Add(new CalculatedSampleDto(
                variant.Values,
                variant.Expected,
                CalculatedText.FormatAnswer(variant.Expected, key.AnswerDecimals, request.Language),
                text is null ? null : CalculatedText.Substitute(text, key, variant.Values, request.Language)));
        }

        var stable = CalculatedSampler.StabilityProblem(key, CalculatedSampler.PublishSamples, RandomNumberGenerator.GetInt32) is null;
        var unused = key.Variables.Select(v => v.Name).Where(n => !formula.UsedVariables.Contains(n)).ToList();
        return new CalculatedPreviewDto(samples, stable, unused);
    }
}
