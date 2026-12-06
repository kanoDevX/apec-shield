using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using ApecShield.Domain.Ai;
using ApecShield.Infrastructure.Ai.Contracts;
using Microsoft.Extensions.Logging;
using Polly.CircuitBreaker;
using Polly.Timeout;

namespace ApecShield.Infrastructure.Ai;

/// <summary>
/// Typed client of the AI service. Signing (<see cref="Signing.HmacSigningHandler"/>), retries with jitter and the
/// circuit breaker are handlers of the underlying <see cref="HttpClient"/>; this class only builds bodies and
/// classifies answers. Response bodies of failures are never logged (they might echo request data).
/// </summary>
internal sealed partial class AiServiceClient(HttpClient http, ILogger<AiServiceClient> logger) : IAiServiceClient
{
    public const string HttpClientName = "ai-service";
    private const int MaxPollResponseBytes = 2 * 1024 * 1024;

    public Task<AiSubmitOutcome> SubmitImportAsync(ImportMeta meta, ReadOnlyMemory<byte> file, string contentType,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(meta);
        return SendMultipartAsync("v1/jobs/question-import", meta, meta.JobId, meta.FileName, file, contentType, cancellationToken);
    }

    public Task<AiSubmitOutcome> SubmitGenerationAsync(GenerationMeta meta, ReadOnlyMemory<byte> file, string contentType,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(meta);
        return SendMultipartAsync("v1/jobs/question-generation", meta, meta.JobId, meta.FileName, file, contentType,
            cancellationToken);
    }

    public Task<AiSubmitOutcome> SubmitPreparedAsync(AiJobType type, Guid jobId, string requestJson, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(requestJson);
        var content = new StringContent(requestJson, Encoding.UTF8, "application/json");
        return SendAsync(HttpMethod.Post, PreparedPath(type), content, jobId, cancellationToken);
    }

    internal static string PreparedPath(AiJobType type) => type switch
    {
        AiJobType.Translation => "v1/jobs/translation",
        AiJobType.QualityReview => "v1/jobs/quality-review",
        AiJobType.EssayAssist => "v1/jobs/essay-assist",
        AiJobType.CalculatedVariants => "v1/jobs/calculated-variants",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Not a prepared (JSON) job type."),
    };

    public Task<AiSubmitOutcome> SubmitAttemptAnalysisAsync(AttemptAnalysisRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return SendJsonAsync("v1/jobs/attempt-analysis", request, request.JobId, cancellationToken);
    }

    public Task<AiSubmitOutcome> SubmitCohortAnalysisAsync(CohortAnalysisRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return SendJsonAsync("v1/jobs/cohort-analysis", request, request.JobId, cancellationToken);
    }

    public async Task<AiCallbackEnvelope?> GetJobAsync(Guid jobId, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.GetAsync(
                new Uri(string.Create(CultureInfo.InvariantCulture, $"v1/jobs/{jobId:D}"), UriKind.Relative),
                HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (response.StatusCode != HttpStatusCode.OK || response.Content.Headers.ContentLength > MaxPollResponseBytes)
            {
                return null;
            }

            var body = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            return body.Length > MaxPollResponseBytes ? null : JsonSerializer.Deserialize<AiCallbackEnvelope>(body, AiJson.Options);
        }
        catch (Exception ex) when (IsTransient(ex, cancellationToken) || ex is JsonException)
        {
            LogPollFailed(logger, ex, jobId);
            return null;
        }
    }

    private async Task<AiSubmitOutcome> SendMultipartAsync<TMeta>(string path, TMeta meta, Guid jobId, string fileName,
        ReadOnlyMemory<byte> file, string contentType, CancellationToken cancellationToken)
    {
        using var form = new MultipartFormDataContent();
        var metaPart = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(meta, AiJson.Options));
        metaPart.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        form.Add(metaPart, "meta");
        var filePart = new ReadOnlyMemoryContent(file);
        filePart.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(filePart, "file", fileName);
        return await SendAsync(HttpMethod.Post, path, form, jobId, cancellationToken);
    }

    private Task<AiSubmitOutcome> SendJsonAsync<T>(string path, T body, Guid jobId, CancellationToken cancellationToken)
    {
        var content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(body, AiJson.Options));
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return SendAsync(HttpMethod.Post, path, content, jobId, cancellationToken);
    }

    private async Task<AiSubmitOutcome> SendAsync(HttpMethod method, string path, HttpContent content, Guid jobId,
        CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(method, new Uri(path, UriKind.Relative)) { Content = content };
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            var outcome = Classify(response.StatusCode);
            if (outcome != AiSubmitOutcome.Accepted)
            {
                LogSubmitFailed(logger, jobId, (int)response.StatusCode, outcome);
            }

            return outcome;
        }
        catch (Exception ex) when (IsTransient(ex, cancellationToken))
        {
            LogUnreachable(logger, ex, jobId);
            return AiSubmitOutcome.Unavailable;
        }
    }

    internal static AiSubmitOutcome Classify(HttpStatusCode status) => (int)status switch
    {
        >= 200 and < 300 => AiSubmitOutcome.Accepted,
        408 or 429 or >= 500 => AiSubmitOutcome.Unavailable,
        _ => AiSubmitOutcome.Rejected,
    };

    private static bool IsTransient(Exception exception, CancellationToken cancellationToken) =>
        exception is HttpRequestException or TimeoutRejectedException or BrokenCircuitException
        || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested);

    [LoggerMessage(Level = LogLevel.Warning, Message = "AI service answered {StatusCode} for job {JobId} ({Outcome})")]
    private static partial void LogSubmitFailed(ILogger logger, Guid jobId, int statusCode, AiSubmitOutcome outcome);

    [LoggerMessage(Level = LogLevel.Warning, Message = "AI service unreachable for job {JobId}")]
    private static partial void LogUnreachable(ILogger logger, Exception exception, Guid jobId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Polling the AI service for job {JobId} failed")]
    private static partial void LogPollFailed(ILogger logger, Exception exception, Guid jobId);
}
