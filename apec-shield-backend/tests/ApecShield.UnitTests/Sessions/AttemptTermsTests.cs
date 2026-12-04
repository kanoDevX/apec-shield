using ApecShield.Domain.Accommodations;
using ApecShield.Domain.Common;
using ApecShield.Domain.Tests;

namespace ApecShield.UnitTests.Sessions;

public sealed class AttemptTermsTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 1, 8, 0, 0, TimeSpan.Zero);

    internal static Test NewTest(TestKind kind = TestKind.Exam, int duration = 40) => Test.Create(Guid.NewGuid(), new TestSettings(
        "Drilling fluids", ContentLanguage.En, duration, Now, Now.AddDays(1), Kind: kind,
        AntiCheat: TestKindPreset.For(kind).AntiCheat));

    private static StudentAccommodation Accommodation(decimal? multiplier, int? extra = null)
    {
        var accommodation = StudentAccommodation.Create(Guid.NewGuid());
        accommodation.Set(multiplier, extra, null, Guid.NewGuid(), Now);
        return accommodation;
    }

    [Fact]
    public void Multiplier_OneAndAHalfOnFortyMinutes_GivesSixty()
    {
        var terms = AttemptTerms.Resolve(NewTest(duration: 40), accommodation: Accommodation(1.5m));

        terms.DurationMinutes.ShouldBe(60);
        terms.BaseDurationMinutes.ShouldBe(40);
        AttemptTerms.Label(terms.TimeMultiplier, terms.AccommodationMinutes, terms.HasOverride).ShouldBe("+50 % time");
    }

    [Theory]
    [InlineData(45, 1.25, 0, 56)]
    [InlineData(45, 1.0, 10, 55)]
    [InlineData(300, 3.0, 0, 600)]
    [InlineData(400, 1.5, 240, 600)]
    public void EffectiveDuration_RoundsAndCaps(int baseMinutes, double multiplier, int extra, int expected) =>
        AttemptTerms.EffectiveDuration(baseMinutes, (decimal)multiplier, extra).ShouldBe(expected);

    [Fact]
    public void StudentOverride_BeatsGroupOverride()
    {
        var test = NewTest();
        var group = TestOverride.Create(Guid.NewGuid(), null, Guid.NewGuid(), new TestOverrideTerms("Group trip", DurationMinutes: 50,
            ExtraAttempts: 1), Guid.NewGuid());
        var student = TestOverride.Create(Guid.NewGuid(), Guid.NewGuid(), null, new TestOverrideTerms("Medical", DurationMinutes: 70),
            Guid.NewGuid());

        var terms = AttemptTerms.Resolve(test, student, group);

        terms.DurationMinutes.ShouldBe(70);
        terms.MaxAttempts.ShouldBe(test.MaxAttempts + 1); // the student override leaves attempts to the group
        terms.HasOverride.ShouldBeTrue();
    }

    [Fact]
    public void Override_AndAccommodation_Combine()
    {
        var test = NewTest();
        var student = TestOverride.Create(Guid.NewGuid(), Guid.NewGuid(), null, new TestOverrideTerms("Retake", DurationMinutes: 30),
            Guid.NewGuid());

        var terms = AttemptTerms.Resolve(test, student, accommodation: Accommodation(2m, 5));

        terms.DurationMinutes.ShouldBe(65);
        AttemptTerms.Label(terms.TimeMultiplier, terms.AccommodationMinutes, terms.HasOverride).ShouldBe("+100 % time, +5 min, override");
    }

    [Fact]
    public void Practice_IgnoresAccommodation()
    {
        var terms = AttemptTerms.Resolve(NewTest(TestKind.Practice), accommodation: Accommodation(2m));

        terms.DurationMinutes.ShouldBe(40);
        terms.TimeMultiplier.ShouldBe(1m);
    }

    [Fact]
    public void DeadlineFor_NeverPassesTheWindow()
    {
        var test = NewTest(duration: 120);
        var terms = AttemptTerms.Resolve(test);
        var lateStart = test.AvailableUntil.AddMinutes(-30);

        terms.DeadlineFor(lateStart).ShouldBe(test.AvailableUntil);
    }

    [Theory]
    [InlineData(0.9)]
    [InlineData(3.01)]
    public void Accommodation_RejectsMultiplierOutOfRange(double multiplier) =>
        Should.Throw<DomainException>(() => Accommodation((decimal)multiplier)).Code.ShouldBe("ACCOMMODATION_MULTIPLIER_INVALID");

    [Fact]
    public void Override_RequiresReasonAndOneTarget()
    {
        Should.Throw<DomainException>(() => TestOverride.Create(Guid.NewGuid(), Guid.NewGuid(), null,
            new TestOverrideTerms(" ", DurationMinutes: 50), Guid.NewGuid())).Code.ShouldBe("OVERRIDE_REASON_REQUIRED");
        Should.Throw<DomainException>(() => TestOverride.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            new TestOverrideTerms("Both", DurationMinutes: 50), Guid.NewGuid())).Code.ShouldBe(TestOverride.TargetInvalidCode);
    }
}
