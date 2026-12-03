namespace ApecShield.Application.Features.Admin.BulkImport;

public sealed record CredentialSlip(string FileName, string ContentType, byte[] Content);
