using System.Text.Json;
using ApecShield.Application.Features.Bank;
using ApecShield.Domain.Bank;
using ApecShield.Domain.Common;

namespace ApecShield.Infrastructure.Bank;

/// <summary>Field-level difference between two versions of a bank question, as JSON values.</summary>
internal static class VersionDiff
{
    public static VersionDiffDto Compare(BankQuestionVersion from, BankQuestionVersion to)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        var before = Fields(from);
        var after = Fields(to);
        var changes = before.Keys
            .Where(field => !string.Equals(before[field]?.GetRawText(), after[field]?.GetRawText(), StringComparison.Ordinal))
            .Select(field => new FieldChangeDto(field, before[field], after[field]))
            .ToList();
        return new VersionDiffDto(from.VersionNo, to.VersionNo, changes);
    }

    private static Dictionary<string, JsonElement?> Fields(BankQuestionVersion v) => new(StringComparer.Ordinal)
    {
        ["type"] = Json(v.Type),
        ["text"] = Json(v.Text),
        ["points"] = Json(v.Points),
        ["difficulty"] = Json(v.Difficulty),
        ["options"] = Json(v.Options),
        ["answerKey"] = Json(v.AnswerKey),
        ["explanation"] = Json(v.Explanation),
        ["imageFileId"] = Json(v.ImageFileId),
        ["imageAltText"] = Json(v.ImageAltText),
    };

    private static JsonElement? Json<T>(T value) =>
        value is null ? null : JsonSerializer.SerializeToElement(value, DomainJson.Options);
}
