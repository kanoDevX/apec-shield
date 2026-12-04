namespace ApecShield.Application.Features.Interop;

/// <summary>An export file. <see cref="Skipped"/> counts questions the format cannot represent.</summary>
public sealed record ExportFileDto(byte[] Content, string ContentType, string FileName, int Exported, int Skipped);
