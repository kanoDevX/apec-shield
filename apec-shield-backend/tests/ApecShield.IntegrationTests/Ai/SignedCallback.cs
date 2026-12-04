namespace ApecShield.IntegrationTests.Ai;

/// <summary>A callback exactly as the AI service would send it, so tests can replay or tamper with it.</summary>
public sealed record SignedCallback(byte[] Body, string KeyId, long Timestamp, string Nonce, string Signature)
{
    public SignedCallback WithSignature(string signature) => this with { Signature = signature };
}
