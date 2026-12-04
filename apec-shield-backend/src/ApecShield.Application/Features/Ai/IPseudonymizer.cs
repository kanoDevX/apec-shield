namespace ApecShield.Application.Features.Ai;

/// <summary>
/// Stable, non-reversible references for data sent to the AI service (spec §12.7):
/// <c>HMAC_SHA256(PSEUDONYM_PEPPER, "&lt;kind&gt;:&lt;guid&gt;")</c> truncated to 16 hex characters with a kind prefix.
/// Without the pepper a ref cannot be linked back to an id.
/// </summary>
public interface IPseudonymizer
{
    /// <summary>E.g. <c>a_3f9c0d1e2b4a5c6d</c> for an attempt.</summary>
    string Ref(PseudonymKind kind, Guid id);

    /// <summary>
    /// Opaque token of a canonical answer of a question (<c>x_…</c>): identical answers to the same question
    /// get the same token, so the AI service can compare answers without seeing their content.
    /// </summary>
    string AnswerToken(Guid questionId, string canonicalAnswer);
}
