using ApecShield.Domain.Sessions;
using ApecShield.Infrastructure.Sessions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Time.Testing;

namespace ApecShield.UnitTests.Sessions;

public sealed class SessionPinsTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 9, 1, 9, 0, 5, TimeSpan.Zero));
    private readonly SessionPins _pins;
    private readonly ExamSession _session;

    public SessionPinsTests()
    {
        _pins = new SessionPins(new EphemeralDataProtectionProvider(), _time);
        _session = ExamSession.Create(Guid.NewGuid(), Guid.NewGuid(), "Room 214", 10, LateJoinTimeMode.FromSessionStart,
            _pins.NewProtectedSecret());
    }

    [Fact]
    public void Current_IsSixDigitsAndValidUntilTheNextStep()
    {
        var (pin, validUntil) = _pins.Current(_session);

        pin.Length.ShouldBe(6);
        pin.All(char.IsAsciiDigit).ShouldBeTrue();
        validUntil.ShouldBe(new DateTimeOffset(2026, 9, 1, 9, 0, 30, TimeSpan.Zero));
    }

    [Fact]
    public void CurrentAndPreviousStep_AreAccepted()
    {
        var (pin, _) = _pins.Current(_session);

        _time.Advance(TimeSpan.FromSeconds(SessionPins.StepSeconds));
        _pins.Matches(_session, pin).ShouldBeTrue();
        _pins.Matches(_session, _pins.Current(_session).Pin).ShouldBeTrue();
    }

    [Fact]
    public void OldPin_IsRejected()
    {
        var (pin, _) = _pins.Current(_session);

        _time.Advance(TimeSpan.FromSeconds(SessionPins.StepSeconds * 2));

        _pins.Matches(_session, pin).ShouldBeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("12a456")]
    [InlineData("1234567")]
    public void MalformedPin_IsRejected(string pin) => _pins.Matches(_session, pin).ShouldBeFalse();

    [Fact]
    public void Compute_IsDeterministicPerStepAndSecret()
    {
        var secret = new byte[20];
        SessionPins.Compute(secret, 1).ShouldBe(SessionPins.Compute(secret, 1));
        SessionPins.Compute(secret, 1).ShouldNotBe(SessionPins.Compute(secret, 2));
    }

    [Fact]
    public void Secret_IsStoredProtected() => _session.PinSecret.Length.ShouldBeGreaterThan(20);
}
