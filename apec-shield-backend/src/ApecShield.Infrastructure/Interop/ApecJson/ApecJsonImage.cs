namespace ApecShield.Infrastructure.Interop.ApecJson;

/// <summary>An image of an APEC JSON question: a file inside the zip (<c>images/…</c>).</summary>
internal sealed record ApecJsonImage(string File, string? AltText);
