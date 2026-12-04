using System.Security.Cryptography;
using System.Text;
using ApecShield.Application.Features.Ai;
using ApecShield.Infrastructure.Ai;

namespace ApecShield.UnitTests.Ai;

public sealed class PseudonymizerTests
{
    [Fact]
    public void Ref_IsPrefixedTruncatedHmacOfKindAndId()
    {
        const string pepper = "pepper-pepper-pepper-pepper-pepper-42";
        var id = Guid.NewGuid();

        var reference = AiTestData.Pseudonymizer(pepper).Ref(PseudonymKind.Attempt, id);

        var expected = Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(pepper),
            Encoding.UTF8.GetBytes($"attempt:{id:D}")))[..16];
        reference.ShouldBe("a_" + expected);
    }

    [Fact]
    public void Ref_IsStable_KindSpecific_AndPepperDependent()
    {
        var id = Guid.NewGuid();
        var pseudonymizer = AiTestData.Pseudonymizer();

        pseudonymizer.Ref(PseudonymKind.Question, id).ShouldBe(pseudonymizer.Ref(PseudonymKind.Question, id));
        pseudonymizer.Ref(PseudonymKind.Question, id).ShouldStartWith("q_");
        pseudonymizer.Ref(PseudonymKind.Test, id).ShouldStartWith("t_");
        pseudonymizer.Ref(PseudonymKind.Test, id)[2..].ShouldNotBe(pseudonymizer.Ref(PseudonymKind.Question, id)[2..]);
        AiTestData.Pseudonymizer().Ref(PseudonymKind.Question, id).ShouldNotBe(pseudonymizer.Ref(PseudonymKind.Question, id));
    }

    [Fact]
    public void AnswerToken_MatchesEqualAnswersOfTheSameQuestionOnly()
    {
        var pseudonymizer = AiTestData.Pseudonymizer();
        var question = Guid.NewGuid();

        pseudonymizer.AnswerToken(question, "A").ShouldBe(pseudonymizer.AnswerToken(question, "A"));
        pseudonymizer.AnswerToken(question, "A").ShouldNotBe(pseudonymizer.AnswerToken(question, "B"));
        pseudonymizer.AnswerToken(question, "A").ShouldNotBe(pseudonymizer.AnswerToken(Guid.NewGuid(), "A"));
        pseudonymizer.AnswerToken(question, "A").ShouldStartWith("x_");
    }

    [Fact]
    public void Map_ResolvesOnlyKnownRefsOfTheRightKind()
    {
        var pseudonymizer = AiTestData.Pseudonymizer();
        var map = new PseudonymMap(pseudonymizer);
        var attempt = Guid.NewGuid();
        var reference = map.Add(PseudonymKind.Attempt, attempt);

        var parsed = PseudonymMap.Parse(map.ToJson());

        parsed.TryResolve(reference, PseudonymKind.Attempt, out var resolved).ShouldBeTrue();
        resolved.ShouldBe(attempt);
        parsed.TryResolve(reference, PseudonymKind.Question, out _).ShouldBeFalse();
        parsed.TryResolve(pseudonymizer.Ref(PseudonymKind.Attempt, Guid.NewGuid()), PseudonymKind.Attempt, out _).ShouldBeFalse();
        parsed.TryResolve(null, PseudonymKind.Attempt, out _).ShouldBeFalse();
    }
}
