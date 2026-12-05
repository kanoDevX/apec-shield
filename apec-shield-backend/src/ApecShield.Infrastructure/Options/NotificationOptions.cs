using System.ComponentModel.DataAnnotations;

namespace ApecShield.Infrastructure.Options;

/// <summary>Outbox dispatch (F16). Section <c>Notifications</c>.</summary>
public sealed class NotificationOptions
{
    public const string SectionName = "Notifications";

    public bool BackgroundEnabled { get; set; } = true;

    [Range(1, 300)]
    public int PollSeconds { get; set; } = 2;

    [Range(1, 1000)]
    public int BatchSize { get; set; } = 50;
}
