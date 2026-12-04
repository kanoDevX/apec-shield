using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Ai;

/// <summary>
/// Applies an authenticated AI service callback (spec §12.3). The body has already passed the HMAC check;
/// its content is still validated against typed contracts before anything is stored.
/// </summary>
public interface IAiCallbackHandler
{
    Task<Result<AiCallbackOutcome>> HandleAsync(ReadOnlyMemory<byte> body, CancellationToken cancellationToken);
}
