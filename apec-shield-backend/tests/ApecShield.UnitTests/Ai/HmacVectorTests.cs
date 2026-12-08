using System.Text;
using System.Text.Json;
using ApecShield.Infrastructure.Ai.Signing;

namespace ApecShield.UnitTests.Ai;

/// <summary>
/// Spec §12.1: the API and the AI service compute the same signature. The vectors live in
/// <c>apec-shield-ai/tests/hmac_vectors.json</c> and are checked by both test suites (AI prompt 01).
/// </summary>
public sealed class HmacVectorTests
{
    public static TheoryData<string> Names() => new(Vectors().Select(v => v.GetProperty("name").GetString()!));

    [Theory]
    [MemberData(nameof(Names))]
    public void Signature_MatchesTheSharedVector(string name)
    {
        var vector = Vectors().Single(v => string.Equals(v.GetProperty("name").GetString(), name, StringComparison.Ordinal));

        var signature = HmacSignature.Compute(
            Encoding.UTF8.GetBytes(vector.GetProperty("secret").GetString()!),
            vector.GetProperty("timestamp").GetInt64(),
            vector.GetProperty("nonce").GetString()!,
            vector.GetProperty("method").GetString()!,
            vector.GetProperty("path").GetString()!,
            Convert.FromBase64String(vector.GetProperty("bodyBase64").GetString()!));

        signature.ShouldBe(vector.GetProperty("signature").GetString());
        HmacSignature.Matches(signature, vector.GetProperty("signature").GetString()).ShouldBeTrue();
    }

    private static List<JsonElement> Vectors()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "apec-shield-ai", "tests", "hmac_vectors.json")))
        {
            dir = dir.Parent;
        }

        var path = Path.Combine(dir?.FullName ?? throw new InvalidOperationException("hmac_vectors.json not found."),
            "apec-shield-ai", "tests", "hmac_vectors.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.GetProperty("vectors").EnumerateArray().Select(v => v.Clone()).ToList();
    }
}
