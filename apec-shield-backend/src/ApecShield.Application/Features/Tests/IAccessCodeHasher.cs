namespace ApecShield.Application.Features.Tests;

/// <summary>Salted, slow hash for test access codes; verification is constant-time.</summary>
public interface IAccessCodeHasher
{
    string Hash(string accessCode);

    bool Verify(string? storedHash, string? presented);
}
