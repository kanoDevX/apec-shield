using ApecShield.Application.Features.Appeals;
using ApecShield.Domain.Appeals;
using ApecShield.Domain.Common;

namespace ApecShield.UnitTests.Academic;

public sealed class AppealDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);
    private const string Text = "Мой ответ верен: в задаче не указана единица измерения.";

    private static Appeal NewAppeal() => Appeal.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Text);

    [Fact]
    public void Create_NeedsAtLeast20Characters() =>
        Should.Throw<DomainException>(() => Appeal.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "too short"))
            .Code.ShouldBe("APPEAL_TEXT_INVALID");

    [Fact]
    public void Accept_RecordsThePointChange()
    {
        var appeal = NewAppeal();
        appeal.Resolve(accept: true, reply: null, Guid.NewGuid(), Now, 0m, 2m);
        appeal.Status.ShouldBe(AppealStatus.Accepted);
        appeal.PointsBefore.ShouldBe(0m);
        appeal.PointsAfter.ShouldBe(2m);
    }

    [Fact]
    public void Reject_NeedsAReply_AndCannotChangePoints()
    {
        Should.Throw<DomainException>(() => NewAppeal().Resolve(false, null, Guid.NewGuid(), Now, null, null))
            .Code.ShouldBe("APPEAL_REPLY_REQUIRED");
        Should.Throw<DomainException>(() => NewAppeal().Resolve(false, "No.", Guid.NewGuid(), Now, 0m, 1m))
            .Code.ShouldBe("APPEAL_REGRADE_ON_REJECT");
    }

    [Fact]
    public void Resolve_Twice_IsAConflict()
    {
        var appeal = NewAppeal();
        appeal.Resolve(false, "The key is correct.", Guid.NewGuid(), Now, null, null);
        Should.Throw<DomainException>(() => appeal.Resolve(true, null, Guid.NewGuid(), Now, null, null))
            .Code.ShouldBe(Appeal.AlreadyResolvedCode);
    }

    [Fact]
    public void Window_StartsAtTheLaterOfAttemptEndAndTestWindowEnd()
    {
        var ended = Now;
        var windowEnd = Now.AddDays(2);
        AppealWindow.ClosesAt(ended, windowEnd, 3).ShouldBe(windowEnd.AddDays(3));
        AppealWindow.ClosesAt(windowEnd.AddDays(1), windowEnd, 3).ShouldBe(windowEnd.AddDays(4));
        Should.Throw<DomainException>(() => AppealWindow.EnsureValidDays(31));
        Should.NotThrow(() => AppealWindow.EnsureValidDays(0));
    }

    [Theory]
    [InlineData("short", false)]
    [InlineData(Text, true)]
    public void CreateValidator_ChecksTextLength(string text, bool valid) =>
        new CreateAppealRequestValidator().Validate(new CreateAppealRequest(Guid.NewGuid(), text)).IsValid.ShouldBe(valid);
}
