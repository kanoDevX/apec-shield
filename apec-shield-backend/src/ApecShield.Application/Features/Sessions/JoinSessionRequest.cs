using ApecShield.Application.Common.Logging;

namespace ApecShield.Application.Features.Sessions;

/// <summary>The 6-digit room PIN shown on the projector.</summary>
public sealed record JoinSessionRequest([property: Sensitive] string Pin);
