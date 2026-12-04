using ApecShield.Application.Common.Logging;

namespace ApecShield.Application.Features.Accommodations;

/// <summary>Time multiplier 1.0–3.0 (two decimals) and/or 0–240 extra minutes; the note is visible to Admin only.</summary>
public sealed record SaveAccommodationRequest(decimal? TimeMultiplier, int? ExtraMinutes, [property: Sensitive] string? Note = null);
