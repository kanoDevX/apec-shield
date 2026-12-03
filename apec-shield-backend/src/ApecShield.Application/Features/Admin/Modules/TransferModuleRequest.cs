namespace ApecShield.Application.Features.Admin.Modules;

public sealed record TransferModuleRequest(Guid NewTeacherId, string Reason);
