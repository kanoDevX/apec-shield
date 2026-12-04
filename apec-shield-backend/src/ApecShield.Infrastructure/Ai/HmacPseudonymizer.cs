using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ApecShield.Application.Features.Ai;
using ApecShield.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Ai;

/// <summary><see cref="IPseudonymizer"/> with <c>PSEUDONYM_PEPPER</c> as the HMAC key (spec §12.7).</summary>
internal sealed class HmacPseudonymizer(IOptions<AiServiceOptions> options) : IPseudonymizer
{
    private const int RefHexLength = 16;
    private readonly byte[] _pepper = Encoding.UTF8.GetBytes(options.Value.PseudonymPepper);

    public string Ref(PseudonymKind kind, Guid id) =>
        Prefix(kind) + Hash(string.Create(CultureInfo.InvariantCulture, $"{Name(kind)}:{id:D}"));

    public string AnswerToken(Guid questionId, string canonicalAnswer)
    {
        ArgumentNullException.ThrowIfNull(canonicalAnswer);
        return "x_" + Hash(string.Create(CultureInfo.InvariantCulture, $"answer:{questionId:D}:{canonicalAnswer}"));
    }

    public static string Prefix(PseudonymKind kind) => kind switch
    {
        PseudonymKind.Attempt => "a_",
        PseudonymKind.Test => "t_",
        _ => "q_",
    };

    private static string Name(PseudonymKind kind) => kind switch
    {
        PseudonymKind.Attempt => "attempt",
        PseudonymKind.Test => "test",
        _ => "question",
    };

    private string Hash(string value) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(_pepper, Encoding.UTF8.GetBytes(value)))[..RefHexLength];
}
