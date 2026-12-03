using System.Data;
using System.Data.Common;
using ApecShield.Infrastructure.Persistence.Security;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ApecShield.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Writes the caller's identity into SQL Server <c>SESSION_CONTEXT</c> (read-only) every time a
/// connection is opened, so row-level security policies can filter rows. Pooled connections are reset
/// with <c>sp_reset_connection</c> on reuse, which clears the session context; an anonymous caller
/// therefore always starts with an empty context and sees no protected rows.
/// </summary>
internal sealed class SessionContextConnectionInterceptor(IDbSessionContextSource source) : DbConnectionInterceptor
{
    internal const string SetContextSql =
        "EXEC sp_set_session_context @key = N'UserId', @value = @userId, @read_only = 1; " +
        "EXEC sp_set_session_context @key = N'Role', @value = @role, @read_only = 1;";

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var command = CreateCommand(connection);
        command?.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        await using var command = CreateCommand(connection);
        if (command is not null)
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private DbCommand? CreateCommand(DbConnection connection)
    {
        var values = source.Current;
        if (values.IsEmpty)
        {
            return null;
        }

        var command = connection.CreateCommand();
        command.CommandText = SetContextSql;
        command.CommandType = CommandType.Text;
        command.Parameters.Add(new SqlParameter("@userId", SqlDbType.UniqueIdentifier)
        {
            Value = values.UserId is { } id ? id : DBNull.Value,
        });
        command.Parameters.Add(new SqlParameter("@role", SqlDbType.NVarChar, 16)
        {
            Value = values.Role is { } role ? role : DBNull.Value,
        });
        return command;
    }
}
