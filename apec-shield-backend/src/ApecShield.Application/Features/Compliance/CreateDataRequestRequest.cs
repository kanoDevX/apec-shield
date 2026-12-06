using ApecShield.Domain.Compliance;

namespace ApecShield.Application.Features.Compliance;

public sealed record CreateDataRequestRequest(DataRequestKind Kind, string? Note = null);
