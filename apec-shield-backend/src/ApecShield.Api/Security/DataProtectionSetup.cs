using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.DataProtection;

namespace ApecShield.Api.Security;

/// <summary>
/// Data Protection key ring (antiforgery tokens, MFA tickets, protected import data). Section <c>DataProtection</c>:
/// <list type="bullet">
/// <item><c>KeysPath</c>: directory for the key ring (outside the web root; restrict its ACL to the service account).</item>
/// <item><c>CertificatePath</c> / <c>CertificatePassword</c>: PFX that encrypts the keys at rest (Linux containers).
/// Without it, Windows hosts encrypt with machine DPAPI.</item>
/// </list>
/// Outside Development and Testing both a key path and at-rest encryption are required, otherwise start-up fails.
/// </summary>
internal static class DataProtectionSetup
{
    public const string SectionName = "DataProtection";

    public static IServiceCollection AddApecDataProtection(this IServiceCollection services, IConfiguration configuration,
        IHostEnvironment environment)
    {
        var section = configuration.GetSection(SectionName);
        var keysPath = section["KeysPath"];
        var certificatePath = section["CertificatePath"];
        var strict = !environment.IsDevelopment() && !environment.IsEnvironment("Testing");

        var builder = services.AddDataProtection().SetApplicationName("ApecShield");
        if (string.IsNullOrWhiteSpace(keysPath))
        {
            return strict
                ? throw new InvalidOperationException("DataProtection:KeysPath must be configured outside Development.")
                : services;
        }

        builder.PersistKeysToFileSystem(new DirectoryInfo(keysPath));
        if (!string.IsNullOrWhiteSpace(certificatePath))
        {
            builder.ProtectKeysWithCertificate(
                X509CertificateLoader.LoadPkcs12FromFile(certificatePath, section["CertificatePassword"]));
        }
        else if (OperatingSystem.IsWindows())
        {
            builder.ProtectKeysWithDpapi(protectToLocalMachine: true);
        }
        else if (strict)
        {
            throw new InvalidOperationException(
                "DataProtection:CertificatePath must be configured: keys must be encrypted at rest on non-Windows hosts.");
        }

        return services;
    }
}
