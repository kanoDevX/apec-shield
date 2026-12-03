using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Persistence;

internal static class DbErrors
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    /// <summary>Whether the save failed on the named unique index.</summary>
    public static bool IsUniqueViolation(DbUpdateException exception, string indexName) =>
        exception.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation } sql
        && sql.Message.Contains(indexName, StringComparison.Ordinal);
}
