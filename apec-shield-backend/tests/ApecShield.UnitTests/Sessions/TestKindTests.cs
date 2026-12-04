using ApecShield.Domain.Common;
using ApecShield.Domain.Tests;

namespace ApecShield.UnitTests.Sessions;

public sealed class TestKindTests
{
    [Fact]
    public void Presets_MatchTheKinds()
    {
        TestKindPreset.For(TestKind.Exam).AntiCheat.ViolationMode.ShouldBe(ViolationMode.TerminateImmediately);
        TestKindPreset.For(TestKind.Quiz).AntiCheat.ViolationMode.ShouldBe(ViolationMode.WarnThenTerminate);
        TestKindPreset.For(TestKind.Quiz).AntiCheat.MaxWarnings.ShouldBe(2);
        TestKindPreset.For(TestKind.Practice).AntiCheat.RequireFullscreen.ShouldBeFalse();
        TestKindPreset.For(TestKind.Practice).AllowsSessionsAndNetworks.ShouldBeFalse();
        TestKindPreset.All.Count.ShouldBe(3);
    }

    [Fact]
    public void Practice_CannotRequireASession()
    {
        var test = AttemptTermsTests.NewTest(TestKind.Practice);

        test.IsPractice.ShouldBeTrue();
        Should.Throw<DomainException>(() => test.SetRequireSession(true)).Code.ShouldBe(Test.PracticeRestrictionCode);
    }

    [Fact]
    public void Practice_CannotBeRestrictedToNetworks()
    {
        var test = AttemptTermsTests.NewTest(TestKind.Practice);

        Should.Throw<DomainException>(() => test.UpdateSettings(test.CurrentSettings() with { AllowedNetworkIds = [Guid.NewGuid()] }))
            .Code.ShouldBe(Test.PracticeRestrictionCode);
    }

    [Fact]
    public void Exam_KeepsItsNetworks()
    {
        var test = AttemptTermsTests.NewTest();
        var network = Guid.NewGuid();

        test.UpdateSettings(test.CurrentSettings() with { AllowedNetworkIds = [network, network], RequireSession = true });

        test.AllowedNetworks.Select(n => n.NetworkId).ShouldBe([network]);
        test.RequireSession.ShouldBeTrue();
    }
}
