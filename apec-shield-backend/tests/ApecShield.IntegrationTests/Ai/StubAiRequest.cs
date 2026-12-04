namespace ApecShield.IntegrationTests.Ai;

/// <summary>A request the stub AI service received.</summary>
public sealed record StubAiRequest(string Method, string Path, string? ContentType, byte[] Body, bool SignatureValid)
{
    public string BodyText => System.Text.Encoding.UTF8.GetString(Body);
}
