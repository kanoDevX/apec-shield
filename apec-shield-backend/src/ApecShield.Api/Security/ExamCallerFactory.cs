using ApecShield.Application.Features.Exam;
using ApecShield.Infrastructure.Security;

namespace ApecShield.Api.Security;

/// <summary>
/// Builds the <see cref="ExamCaller"/> of a request or hub connection. The raw IP is passed on only for the network
/// check of a restricted test (a <c>[Sensitive]</c> field, never logged or stored); everything stored uses its keyed hash.
/// </summary>
internal sealed class ExamCallerFactory(IClientHasher hasher)
{
    public ExamCaller Create(HttpContext context, Guid attemptId)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Create(context, ExamCookie.ReadToken(context.Request, attemptId));
    }

    public ExamCaller Create(HttpContext context, string? token)
    {
        ArgumentNullException.ThrowIfNull(context);
        return new ExamCaller(
            context.User.RequiredUserId(),
            token,
            hasher.HashIp(context.Connection.RemoteIpAddress?.ToString()),
            context.Request.Headers.UserAgent.ToString() is { Length: > 0 } agent ? agent : null,
            context.Connection.RemoteIpAddress);
    }
}
