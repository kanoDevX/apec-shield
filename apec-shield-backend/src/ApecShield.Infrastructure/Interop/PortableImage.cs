namespace ApecShield.Infrastructure.Interop;

/// <summary>An image carried by an exchange file (the question image; formats with inline images keep the first one).</summary>
internal sealed record PortableImage(string FileName, byte[] Bytes, string? AltText);
