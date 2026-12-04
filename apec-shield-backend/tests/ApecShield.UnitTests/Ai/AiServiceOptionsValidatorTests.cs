using ApecShield.Infrastructure.Ai;
using ApecShield.Infrastructure.Options;

namespace ApecShield.UnitTests.Ai;

public sealed class AiServiceOptionsValidatorTests
{
    private readonly AiServiceOptionsValidator _validator = new();

    [Fact]
    public void ValidOptions_Pass() => _validator.Validate(null, AiTestData.Options()).Succeeded.ShouldBeTrue();

    [Theory]
    [InlineData("http://evil.example:8000")]
    [InlineData("ftp://ai-service")]
    [InlineData("http://user:pass@ai-service:8000")]
    [InlineData("http://ai-service:8000/api?x=1")]
    [InlineData("http://ai-service:8000/prefix")]
    [InlineData("not a url")]
    public void BaseUrlOutsideTheAllowList_Fails(string url)
    {
        var options = AiTestData.Options();
        options.BaseUrl = url;

        _validator.Validate(null, options).Failed.ShouldBeTrue();
    }

    [Fact]
    public void WeakOrSharedSecrets_Fail()
    {
        var shortSecret = AiTestData.Options();
        shortSecret.InboundSecret = "too-short";
        var lowEntropy = AiTestData.Options();
        lowEntropy.PseudonymPepper = new string('a', 64);
        var shared = AiTestData.Options();
        shared.CallbackSecret = shared.InboundSecret;
        var missing = AiTestData.Options();
        missing.CallbackSecret = string.Empty;

        foreach (var options in new[] { shortSecret, lowEntropy, shared, missing })
        {
            var result = _validator.Validate(null, options);
            result.Failed.ShouldBeTrue();
            result.FailureMessage.ShouldNotContain(options.InboundSecret);
        }
    }

    [Fact]
    public void PreviousCallbackKey_IsValidatedLikeTheCurrentOne()
    {
        var rotation = AiTestData.Options();
        rotation.PreviousCallbackKeyId = "ai-0";
        rotation.PreviousCallbackSecret = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        _validator.Validate(null, rotation).Succeeded.ShouldBeTrue();

        var idOnly = AiTestData.Options();
        idOnly.PreviousCallbackKeyId = "ai-0";
        var sameId = AiTestData.Options();
        sameId.PreviousCallbackKeyId = sameId.CallbackKeyId;
        sameId.PreviousCallbackSecret = rotation.PreviousCallbackSecret;
        var weak = AiTestData.Options();
        weak.PreviousCallbackKeyId = "ai-0";
        weak.PreviousCallbackSecret = "short";
        var inbound = AiTestData.Options();
        inbound.PreviousCallbackKeyId = "ai-0";
        inbound.PreviousCallbackSecret = inbound.InboundSecret;

        foreach (var options in new[] { idOnly, sameId, weak, inbound })
        {
            var result = _validator.Validate(null, options);
            result.Failed.ShouldBeTrue();
            result.FailureMessage.ShouldNotContain(options.InboundSecret);
        }
    }

    [Fact]
    public void InvalidCallbackNetwork_Fails()
    {
        var options = AiTestData.Options();
        options.CallbackAllowedNetworks = ["10.0.0.0/8", "nonsense"];

        _validator.Validate(null, options).Failed.ShouldBeTrue();
    }

    [Theory]
    [InlineData("2026-12-04T17:59:59Z", "2026-12-03T19:00:00Z", "2026-12-04T19:00:00Z")]
    [InlineData("2026-12-04T19:00:00Z", "2026-12-04T19:00:00Z", "2026-12-05T19:00:00Z")]
    public void QuotaDay_IsTheCollegeCalendarDay(string now, string start, string end)
    {
        // Kazakhstan is UTC+5 all year (since 2024): local midnight is 19:00 UTC. A fixed zone keeps the test
        // independent of the machine's time-zone database.
        var zone = TimeZoneInfo.CreateCustomTimeZone("college", TimeSpan.FromHours(5), "College", "College");

        var window = AiQuota.DayWindow(DateTimeOffset.Parse(now, System.Globalization.CultureInfo.InvariantCulture), zone);

        window.Start.ShouldBe(DateTimeOffset.Parse(start, System.Globalization.CultureInfo.InvariantCulture));
        window.End.ShouldBe(DateTimeOffset.Parse(end, System.Globalization.CultureInfo.InvariantCulture));
    }
}
