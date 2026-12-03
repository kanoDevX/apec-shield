using System.Text;
using ApecShield.Infrastructure.Identity.Mfa;

namespace ApecShield.UnitTests.Identity;

public sealed class TotpTests
{
    private static readonly byte[] RfcKey = Encoding.ASCII.GetBytes("12345678901234567890");

    [Theory]
    [InlineData(59L, "287082")]          // RFC 6238 appendix B, SHA-1, last 6 digits
    [InlineData(1111111109L, "081804")]
    [InlineData(1234567890L, "005924")]
    public void Compute_MatchesRfc6238Vectors(long unixSeconds, string expected) =>
        Totp.Compute(RfcKey, Totp.StepAt(DateTimeOffset.FromUnixTimeSeconds(unixSeconds))).ShouldBe(expected);
}
