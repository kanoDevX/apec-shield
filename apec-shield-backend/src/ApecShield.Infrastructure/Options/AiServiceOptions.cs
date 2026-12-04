using System.ComponentModel.DataAnnotations;
using ApecShield.Application.Common.Logging;

namespace ApecShield.Infrastructure.Options;

/// <summary>
/// Connection to the Python AI service (spec §12). Section <c>AiService</c>. The three secrets may also be given as
/// the environment variables <c>AI_INBOUND_SECRET</c>, <c>API_CALLBACK_SECRET</c> and <c>PSEUDONYM_PEPPER</c>
/// (they win over the section). The OpenRouter key is never configured here — it lives only in the AI service.
/// </summary>
public sealed class AiServiceOptions
{
    public const string SectionName = "AiService";

    /// <summary>Minimum length of each secret in bytes (UTF-8), e.g. <c>openssl rand -hex 32</c>.</summary>
    public const int MinimumSecretBytes = 32;

    /// <summary>Base URL of the AI service on the private network, e.g. <c>http://ai-service:8000</c>.</summary>
    [Required]
    public string BaseUrl { get; set; } = string.Empty;

    /// <summary>Host names the base URL may point to (SSRF allow-list; checked at start-up).</summary>
    public string[] AllowedHosts { get; set; } = ["ai-service"];

    /// <summary>Key id sent with requests to the AI service (<c>X-AS-KeyId</c>).</summary>
    [Required]
    [RegularExpression("^[A-Za-z0-9._-]{1,32}$")]
    public string KeyId { get; set; } = "api-1";

    /// <summary>API → AI signing secret (<c>AI_INBOUND_SECRET</c>).</summary>
    [Sensitive]
    public string InboundSecret { get; set; } = string.Empty;

    /// <summary>Key id the AI service uses for callbacks; any other key id is rejected.</summary>
    [Required]
    [RegularExpression("^[A-Za-z0-9._-]{1,32}$")]
    public string CallbackKeyId { get; set; } = "ai-1";

    /// <summary>AI → API callback signing secret (<c>API_CALLBACK_SECRET</c>); must differ from <see cref="InboundSecret"/>.</summary>
    [Sensitive]
    public string CallbackSecret { get; set; } = string.Empty;

    /// <summary>
    /// Rotation window: the key id of the previous callback secret, still accepted until the AI service signs with the
    /// new one (docs/OPERATIONS.md). Must differ from <see cref="CallbackKeyId"/>; empty = no previous key.
    /// </summary>
    [RegularExpression("^[A-Za-z0-9._-]{1,32}$")]
    public string? PreviousCallbackKeyId { get; set; }

    /// <summary>Previous callback secret (<c>API_CALLBACK_SECRET_PREVIOUS</c>), only with <see cref="PreviousCallbackKeyId"/>.</summary>
    [Sensitive]
    public string? PreviousCallbackSecret { get; set; }

    /// <summary>Pepper of the pseudonym HMAC (<c>PSEUDONYM_PEPPER</c>).</summary>
    [Sensitive]
    public string PseudonymPepper { get; set; } = string.Empty;

    /// <summary>Optional CIDR ranges callbacks may come from (e.g. <c>10.0.0.0/8</c>); empty = any (rely on the proxy).</summary>
    public string[] CallbackAllowedNetworks { get; set; } = [];

    [Range(1, 10_000)]
    public int DailyQuotaPerTeacher { get; set; } = 100;

    /// <summary>Total time for one submission to the AI service, retries included.</summary>
    [Range(5, 120)]
    public int RequestTimeoutSeconds { get; set; } = 30;

    /// <summary>First delay of the HTTP retry inside one submission (exponential with jitter).</summary>
    [Range(0, 30_000)]
    public int HttpRetryBaseDelayMilliseconds { get; set; } = 1000;

    /// <summary>First delay before a job is dispatched again after the AI service was unreachable (doubles each time).</summary>
    [Range(1, 3600)]
    public int DispatchRetryBaseSeconds { get; set; } = 30;

    /// <summary>A dispatched job without a callback is polled after this long …</summary>
    [Range(1, 120)]
    public int PollAfterMinutes { get; set; } = 5;

    /// <summary>… and failed with <c>AI_JOB_TIMEOUT</c> after this long.</summary>
    [Range(5, 1440)]
    public int JobTimeoutMinutes { get; set; } = 60;

    /// <summary>Uploaded import files are deleted after this many hours.</summary>
    [Range(1, 720)]
    public int ImportFileRetentionHours { get; set; } = 24;

    /// <summary>Attempt analyses wait until the test has this many finished attempts (cohort baseline) or closes.</summary>
    [Range(1, 100)]
    public int AttemptAnalysisMinimumCohort { get; set; } = 5;

    /// <summary>Automatic analysis looks at attempts and tests of the last this many days only.</summary>
    [Range(1, 365)]
    public int AutomaticAnalysisLookbackDays { get; set; } = 14;

    [Range(5, 3600)]
    public int MaintenanceIntervalSeconds { get; set; } = 30;

    /// <summary>Background dispatch and maintenance; switched off in tests, which drive them directly.</summary>
    public bool BackgroundEnabled { get; set; } = true;
}
