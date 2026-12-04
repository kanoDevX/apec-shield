namespace ApecShield.Infrastructure.Interop;

/// <summary>Size limits of exchange files (checked before and while parsing).</summary>
internal static class InteropLimits
{
    public const long MaxFileBytes = 10L * 1024 * 1024;
    public const int MaxQuestions = 1000;
    public const int MaxZipEntries = 1000;
    public const long MaxZipEntryBytes = 10L * 1024 * 1024;
    public const long MaxZipTotalBytes = 50L * 1024 * 1024;
    public const double MaxCompressionRatio = 100;
    public const int MaxXmlCharacters = 30_000_000;
}
