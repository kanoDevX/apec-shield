namespace ApecShield.Application.Features.Settings;

/// <summary>A new value; <see langword="null"/> or empty restores the default.</summary>
public sealed record UpdateSettingRequest(string? Value);
