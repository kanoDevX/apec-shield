using System.Security.Cryptography;
using System.Text;
using ApecShield.Infrastructure.Ai.Signing;

namespace ApecShield.UnitTests.Ai;

public sealed class HmacSignatureTests
{
    private static readonly byte[] Secret = Encoding.UTF8.GetBytes("0123456789abcdef0123456789abcdef");

    [Fact]
    public void Compute_FollowsTheContractFormula()
    {
        var body = "{\"jobId\":\"x\"}"u8.ToArray();
        var nonce = "6f1c2a7e-0d3b-4e55-9a51-0f6f0c8a2b11";

        var signature = HmacSignature.Compute(Secret, 1_780_000_000, nonce, "post", "/v1/jobs/attempt-analysis", body);

        // Independent computation of spec §12.1.
        var canonical = $"1780000000.{nonce}.POST./v1/jobs/attempt-analysis.{Convert.ToHexStringLower(SHA256.HashData(body))}";
        var expected = "v1=" + Convert.ToHexStringLower(HMACSHA256.HashData(Secret, Encoding.UTF8.GetBytes(canonical)));
        signature.ShouldBe(expected);
    }

    [Fact]
    public void Compute_ChangesWithAnyInput()
    {
        var baseline = HmacSignature.Compute(Secret, 1, "n", "POST", "/p", "a"u8);

        HmacSignature.Compute(Secret, 2, "n", "POST", "/p", "a"u8).ShouldNotBe(baseline);
        HmacSignature.Compute(Secret, 1, "m", "POST", "/p", "a"u8).ShouldNotBe(baseline);
        HmacSignature.Compute(Secret, 1, "n", "GET", "/p", "a"u8).ShouldNotBe(baseline);
        HmacSignature.Compute(Secret, 1, "n", "POST", "/q", "a"u8).ShouldNotBe(baseline);
        HmacSignature.Compute(Secret, 1, "n", "POST", "/p", "b"u8).ShouldNotBe(baseline);
        HmacSignature.Compute("another-secret-another-secret-xx"u8, 1, "n", "POST", "/p", "a"u8).ShouldNotBe(baseline);
    }

    [Fact]
    public void Matches_IsCaseInsensitiveForHex_AndRejectsOthers()
    {
        var signature = HmacSignature.Compute(Secret, 1, "n", "POST", "/p", "a"u8);

        HmacSignature.Matches(signature, signature.ToUpperInvariant().Replace("V1=", "v1=", StringComparison.Ordinal)).ShouldBeTrue();
        HmacSignature.Matches(signature, signature[..^1] + (signature[^1] == '0' ? '1' : '0')).ShouldBeFalse();
        HmacSignature.Matches(signature, null).ShouldBeFalse();
        HmacSignature.Matches(signature, string.Empty).ShouldBeFalse();
    }
}
