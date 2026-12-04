namespace ApecShield.Application.Features.Ai;

/// <summary>An uploaded file as received; nothing about it is trusted until inspected.</summary>
public sealed record AiUpload(Stream Content, string FileName, long Length);
