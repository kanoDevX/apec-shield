namespace ApecShield.Application.Features.Exam;

/// <summary>Optional facts the exam client reports at start (informational; never trusted for decisions).</summary>
public sealed record ClientInfoDto(int? ScreenWidth, int? ScreenHeight, bool? ExtendedDisplay, string? TimeZone);
