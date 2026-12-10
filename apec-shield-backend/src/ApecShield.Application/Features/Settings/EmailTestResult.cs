namespace ApecShield.Application.Features.Settings;

/// <summary>The masked recipient (e.g. <c>a***@example.com</c>) and when the message was handed to the SMTP server.</summary>
public sealed record EmailTestResult(string SentTo, DateTimeOffset SentAt);
