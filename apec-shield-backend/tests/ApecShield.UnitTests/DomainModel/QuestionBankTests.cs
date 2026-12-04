using ApecShield.Domain.Bank;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.UnitTests.DomainModel;

public sealed class QuestionBankTests
{
    private static readonly Guid Teacher = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private static QuestionContent Content(string text = "Что такое ПВО?") => new(
        QuestionType.SingleChoice, text, 1,
        Options: [new OptionDraft("Оборудование", true), new OptionDraft("Оборона", false)], AnswerKey: new ChoiceKey());

    [Theory]
    [InlineData("  Бурение   Скважин ", "бурение скважин")]
    [InlineData("PDC-долото_v2.1", "pdc-долото_v2.1")]
    public void Tag_IsNormalized(string raw, string expected) => BankQuestionTag.Normalize(raw).ShouldBe(expected);

    [Theory]
    [InlineData("a/b")]
    [InlineData("<script>")]
    [InlineData("   ")]
    public void Tag_WithForbiddenCharacters_IsRejected(string raw) =>
        Should.Throw<DomainException>(() => BankQuestionTag.Normalize(raw)).Code.ShouldBe("BANK_TAG_INVALID");

    [Fact]
    public void Tags_AreDeduplicatedAndLimited()
    {
        BankQuestionTag.NormalizeAll(["Нефть", "нефть ", "газ"]).ShouldBe(["нефть", "газ"]);
        Should.Throw<DomainException>(() => BankQuestionTag.NormalizeAll(Enumerable.Range(0, 11).Select(i => $"t{i}")))
            .Code.ShouldBe("BANK_TOO_MANY_TAGS");
    }

    [Fact]
    public void Category_PathAndDepth_FollowTheParent()
    {
        var root = QuestionBankCategory.Create(Teacher, "Бурение", null);
        var child = QuestionBankCategory.Create(Teacher, "Скважины", root);

        child.Depth.ShouldBe(2);
        child.Path.ShouldBe($"/{root.Id:N}/{child.Id:N}/");
        root.Contains(child).ShouldBeTrue();
        child.Contains(root).ShouldBeFalse();
    }

    [Fact]
    public void Category_CannotNestDeeperThanTheLimit()
    {
        var category = QuestionBankCategory.Create(Teacher, "1", null);
        for (var level = 2; level <= DomainLimits.MaxCategoryDepth; level++)
        {
            category = QuestionBankCategory.Create(Teacher, level.ToString(System.Globalization.CultureInfo.InvariantCulture), category);
        }

        Should.Throw<DomainException>(() => QuestionBankCategory.Create(Teacher, "too deep", category)).Code.ShouldBe("BANK_CATEGORY_TOO_DEEP");
    }

    [Fact]
    public void Category_CannotMoveIntoItsOwnSubtree()
    {
        var root = QuestionBankCategory.Create(Teacher, "A", null);
        var child = QuestionBankCategory.Create(Teacher, "B", root);

        Should.Throw<DomainException>(() => root.MoveUnder(child, subtreeHeight: 1)).Code.ShouldBe("BANK_CATEGORY_CYCLE");
    }

    [Fact]
    public void Category_MoveRebasesDescendants()
    {
        var a = QuestionBankCategory.Create(Teacher, "A", null);
        var b = QuestionBankCategory.Create(Teacher, "B", a);
        var c = QuestionBankCategory.Create(Teacher, "C", b);
        var target = QuestionBankCategory.Create(Teacher, "T", null);

        var oldPrefix = b.MoveUnder(target, subtreeHeight: 1);
        c.Rebase(oldPrefix, b.Path, depthDelta: 0);

        b.Path.ShouldBe($"/{target.Id:N}/{b.Id:N}/");
        c.Path.ShouldBe($"/{target.Id:N}/{b.Id:N}/{c.Id:N}/");
        target.Contains(c).ShouldBeTrue();
    }

    [Fact]
    public void Category_OfAnotherTeacher_CannotBeTheParent()
    {
        var foreign = QuestionBankCategory.Create(Guid.NewGuid(), "Чужая", null);

        Should.Throw<DomainException>(() => QuestionBankCategory.Create(Teacher, "Моя", foreign)).Code.ShouldBe("BANK_CATEGORY_PARENT_INVALID");
    }

    [Fact]
    public void Revise_AddsAVersionOnlyWhenTheContentChanges()
    {
        var category = QuestionBankCategory.Create(Teacher, "Бурение", null);
        var (question, v1) = BankQuestion.Create(category, Content(), "что такое пво", ["пво"], Teacher, Now);

        question.Revise(v1, Content(), "что такое пво", Teacher, Now).ShouldBeNull();
        var v2 = question.Revise(v1, Content("Что такое ПВО? (уточнено)"), "уточнено", Teacher, Now.AddHours(1));

        v2.ShouldNotBeNull();
        v2.VersionNo.ShouldBe(2);
        question.CurrentVersionNo.ShouldBe(2);
        question.CurrentVersionId.ShouldBe(v2.Id);
        v1.Text.ShouldBe("Что такое ПВО?");
    }

    [Fact]
    public void Question_CannotMoveToAnotherOwnersCategory()
    {
        var category = QuestionBankCategory.Create(Teacher, "Моя", null);
        var foreign = QuestionBankCategory.Create(Guid.NewGuid(), "Чужая", null);
        var (question, _) = BankQuestion.Create(category, Content(), "x", null, Teacher, Now);

        Should.Throw<DomainException>(() => question.MoveTo(foreign)).Code.ShouldBe("BANK_MOVE_ACROSS_OWNERS");
    }
}
