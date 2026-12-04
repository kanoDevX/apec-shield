using System.Text.Json;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Ai;
using ApecShield.Infrastructure.Ai.Contracts;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Persistence.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApecShield.Infrastructure.Ai.Results;

/// <summary>
/// <see cref="IAiCallbackHandler"/>: parses the envelope, then applies it in a fresh system scope (the callback has no
/// user, and integrity reports are protected by row-level security).
/// </summary>
internal sealed class AiCallbackHandler(IServiceScopeFactory scopes) : IAiCallbackHandler
{
    public async Task<Result<AiCallbackOutcome>> HandleAsync(ReadOnlyMemory<byte> body, CancellationToken cancellationToken)
    {
        AiCallbackEnvelope? envelope;
        try
        {
            envelope = JsonSerializer.Deserialize<AiCallbackEnvelope>(body.Span, AiJson.Options);
        }
        catch (JsonException)
        {
            envelope = null;
        }

        if (envelope is null || envelope.JobId == Guid.Empty || envelope.Type is null
            || !(string.Equals(envelope.Status, AiResultApplier.CompletedStatus, StringComparison.Ordinal)
                 || string.Equals(envelope.Status, AiResultApplier.FailedStatus, StringComparison.Ordinal)))
        {
            return Error.Validation(AiErrors.CallbackInvalid);
        }

        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SystemSessionScope>().Activate();
        var db = scope.ServiceProvider.GetRequiredService<ApecShieldDbContext>();
        var job = await db.AiJobs.SingleOrDefaultAsync(j => j.Id == envelope.JobId, cancellationToken);
        if (job is null)
        {
            return Error.NotFound(AiErrors.JobNotFound);
        }

        if (!string.Equals(envelope.Type, job.Type.ToString(), StringComparison.Ordinal))
        {
            return Error.Validation(AiErrors.CallbackInvalid, detail: "The job type does not match.");
        }

        var outcome = await scope.ServiceProvider.GetRequiredService<AiResultApplier>()
            .ApplyAsync(job, envelope, cancellationToken);
        return outcome.Changed && string.Equals(job.ErrorCode, AiErrors.ResultInvalid, StringComparison.Ordinal)
            ? Error.Validation(AiErrors.ResultInvalid)
            : outcome;
    }
}
