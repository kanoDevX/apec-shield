using ApecShield.Domain.Common;
using ApecShield.Domain.Questions.Answers;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.UnitTests.DomainModel;

public sealed class JsonPolymorphismTests
{
    [Fact]
    public void Answers_RoundTripWithTypeDiscriminator()
    {
        QuestionAnswer answer = new FillInTheBlanksAnswer(new Dictionary<string, string>(StringComparer.Ordinal) { ["b1"] = "porosity" });

        var json = DomainJson.Serialize(answer);
        var back = DomainJson.Deserialize<QuestionAnswer>(json);

        json.ShouldBe("{\"type\":\"fillInTheBlanks\",\"blanks\":{\"b1\":\"porosity\"}}");
        back.ShouldBeOfType<FillInTheBlanksAnswer>().Blanks["b1"].ShouldBe("porosity");
    }

    [Fact]
    public void Keys_RoundTripWithTypeDiscriminator()
    {
        AnswerKey key = new NumericKey(9.81m, 0.05m, "m/s²");

        var back = DomainJson.Deserialize<AnswerKey>(DomainJson.Serialize(key));

        back.ShouldBe(key);
    }

    [Fact]
    public void UnknownDiscriminator_IsRejected()
    {
        Should.Throw<System.Text.Json.JsonException>(() => DomainJson.Deserialize<QuestionAnswer>("{\"type\":\"script\",\"x\":1}"));
    }
}
