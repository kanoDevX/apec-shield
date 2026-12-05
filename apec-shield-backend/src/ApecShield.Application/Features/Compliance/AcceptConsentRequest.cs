namespace ApecShield.Application.Features.Compliance;

/// <summary>The version the user read (must be the current one) and the language it was shown in.</summary>
public sealed record AcceptConsentRequest(int Version, string Language);
