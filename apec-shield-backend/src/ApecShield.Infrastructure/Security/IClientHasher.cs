namespace ApecShield.Infrastructure.Security;

/// <summary>Keyed hash of client identifiers (IP addresses) for audit and anti-cheat correlation.</summary>
public interface IClientHasher
{
    string? HashIp(string? ip);
}
