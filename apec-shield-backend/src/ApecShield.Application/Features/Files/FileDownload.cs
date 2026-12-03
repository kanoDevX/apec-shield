namespace ApecShield.Application.Features.Files;

/// <summary>A file the caller may read. The stream is owned (and disposed) by the HTTP response.</summary>
public sealed record FileDownload(Stream Content, string ContentType, string DownloadName);
