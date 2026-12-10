using System.Text.Json;
using ApecShield.Application.Features.Ai;
using ApecShield.Domain.Questions;
using ApecShield.Infrastructure.Ai.Contracts;

namespace ApecShield.UnitTests.Ai;

/// <summary>
/// Job parameters are written to <c>AiJob.ParametersJson</c> and read back on dispatch with the same options, which omit
/// nulls and enforce required constructor parameters: every optional value must survive the round trip.
/// </summary>
public sealed class StoredParametersRoundTripTests
{
    [Fact]
    public void GenerationParameters_WithoutTopicHintOrCategory_RoundTrip()
    {
        var parameters = new GenerationParameters(10, [QuestionType.SingleChoice], DifficultyMix.Default, "ru", "lecture.pdf");

        var json = JsonSerializer.Serialize(parameters, AiJson.Options);
        var read = JsonSerializer.Deserialize<GenerationParameters>(json, AiJson.Options);

        json.ShouldNotContain("topicHint");
        read.ShouldNotBeNull();
        read.TopicHint.ShouldBeNull();
        read.BankCategoryId.ShouldBeNull();
        read.FileName.ShouldBe("lecture.pdf");
        read.Types.ShouldBe([QuestionType.SingleChoice]);
    }

    [Fact]
    public void GenerationParameters_WithTopicHint_RoundTrip()
    {
        var category = Guid.NewGuid();
        var parameters = new GenerationParameters(5, [QuestionType.MultipleChoice], DifficultyMix.Default, "en", "notes.docx",
            "Porosity", category);

        var read = JsonSerializer.Deserialize<GenerationParameters>(JsonSerializer.Serialize(parameters, AiJson.Options),
            AiJson.Options);

        read.ShouldBe(parameters with { Types = read!.Types });
        read.TopicHint.ShouldBe("Porosity");
        read.BankCategoryId.ShouldBe(category);
    }
}
