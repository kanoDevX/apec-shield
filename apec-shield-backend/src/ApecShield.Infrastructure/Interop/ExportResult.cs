namespace ApecShield.Infrastructure.Interop;

/// <summary>
/// The bytes of an export file and how many questions the format could not represent. A converter that writes a
/// different container for some exports (e.g. a zip when images are included) overrides extension and content type.
/// </summary>
internal sealed record ExportResult(byte[] Content, int Skipped, string? FileExtension = null, string? ContentType = null);
