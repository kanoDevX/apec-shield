using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Persistence;

internal static class DbErrors
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;
    private const int ConstraintConflict = 547;

    /// <summary>Whether the save failed on the named unique index.</summary>
    public static bool IsUniqueViolation(DbUpdateException exception, string indexName) =>
        exception.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation } sql
        && sql.Message.Contains(indexName, StringComparison.Ordinal);

    /// <summary>Whether the save failed because a foreign key still references the row (or does not resolve).</summary>
    public static bool IsForeignKeyViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: ConstraintConflict };
}
