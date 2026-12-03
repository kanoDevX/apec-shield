namespace ApecShield.Application.Features.Files;

public sealed record StoredFileDto(Guid Id, string ContentType, long SizeBytes, int Width, int Height);
