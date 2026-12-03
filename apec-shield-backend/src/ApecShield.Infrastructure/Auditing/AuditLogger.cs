using System.Text.Json;
using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Common.Auditing;
using ApecShield.Domain.Common;
using ApecShield.Domain.Security;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Security;
using Microsoft.AspNetCore.Http;

namespace ApecShield.Infrastructure.Auditing;

/// <summary>Writes <see cref="AuditLog"/> rows with the acting user and a keyed hash of the client IP.</summary>
internal sealed class AuditLogger(
    ApecShieldDbContext db,
    ICurrentUser currentUser,
    IHttpContextAccessor httpContext,
    IClientHasher hasher,
    TimeProvider time) : IAuditLogger
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void Add(string action, string entityType, string? entityId, object? details = null, Guid? actorId = null)
    {
        var json = details is null ? null : JsonSerializer.Serialize(details, Json);
        if (json is { Length: > DomainLimits.SmallJson })
        {
            json = null; // never fail the business operation because of an oversized audit payload
        }

        db.AuditLogs.Add(AuditLog.Write(
            actorId ?? currentUser.UserId,
            action,
            entityType,
            entityId,
            time.GetUtcNow(),
            hasher.HashIp(httpContext.HttpContext?.Connection.RemoteIpAddress?.ToString()),
            json));
    }

    public async Task WriteAsync(string action, string entityType, string? entityId, object? details = null, Guid? actorId = null,
        CancellationToken cancellationToken = default)
    {
        Add(action, entityType, entityId, details, actorId);
        await db.SaveChangesAsync(cancellationToken);
    }
}
