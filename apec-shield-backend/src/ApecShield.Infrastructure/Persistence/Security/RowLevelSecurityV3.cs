namespace ApecShield.Infrastructure.Persistence.Security;

/// <summary>
/// Question bank (BE10) in the row-level security policy of <see cref="RowLevelSecurityV1"/>.
/// <para>
/// A teacher reads categories they own and categories inside a subtree another teacher shared with them
/// (<c>BankShares.CategoryPath</c> is a prefix of the category path). Questions, versions and tags follow
/// their category with explicit joins, never through another table's predicate. Writing needs ownership or
/// an Editor share; category rows and shares are written by the owner only. Versions are immutable: no
/// user may update or delete them (System only). Draw rules follow their test like questions do.
/// </para>
/// FROZEN once applied: change the policy with a V4 and a new migration.
/// </summary>
internal static class RowLevelSecurityV3
{
    private const string Role = "CAST(SESSION_CONTEXT(N'Role') AS nvarchar(16))";
    private const string UserId = "CAST(SESSION_CONTEXT(N'UserId') AS uniqueidentifier)";

    public static IReadOnlyList<string> Up { get; } =
    [
        // A category (by owner and path): owner, or a teacher a covering subtree was shared with.
        $"""
        CREATE FUNCTION [Security].[fn_BankCategoryRead](@OwnerTeacherId uniqueidentifier, @Path varchar(200))
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} IN (N'Admin', N'System')
               OR ({Role} = N'Teacher' AND (@OwnerTeacherId = {UserId} OR EXISTS (
                      SELECT 1 FROM [dbo].[BankShares] AS s
                      WHERE s.[TeacherId] = {UserId} AND s.[OwnerTeacherId] = @OwnerTeacherId
                        AND @Path LIKE s.[CategoryPath] + '%')));
        """,

        // Categories and shares are written by the bank owner only.
        $"""
        CREATE FUNCTION [Security].[fn_BankOwnerWrite](@OwnerTeacherId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} = N'System' OR ({Role} = N'Teacher' AND @OwnerTeacherId = {UserId});
        """,

        // Shares: the owner and the teacher they were granted to see them.
        $"""
        CREATE FUNCTION [Security].[fn_BankShareRead](@OwnerTeacherId uniqueidentifier, @TeacherId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            WHERE {Role} IN (N'Admin', N'System')
               OR ({Role} = N'Teacher' AND {UserId} IN (@OwnerTeacherId, @TeacherId));
        """,

        // Questions (by category).
        $"""
        CREATE FUNCTION [Security].[fn_BankQuestionRead](@CategoryId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            FROM [dbo].[QuestionBankCategories] AS c
            WHERE c.[Id] = @CategoryId AND (
                  {Role} IN (N'Admin', N'System')
               OR ({Role} = N'Teacher' AND (c.[OwnerTeacherId] = {UserId} OR EXISTS (
                      SELECT 1 FROM [dbo].[BankShares] AS s
                      WHERE s.[TeacherId] = {UserId} AND s.[OwnerTeacherId] = c.[OwnerTeacherId]
                        AND c.[Path] LIKE s.[CategoryPath] + '%'))));
        """,
        $"""
        CREATE FUNCTION [Security].[fn_BankQuestionWrite](@CategoryId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            FROM [dbo].[QuestionBankCategories] AS c
            WHERE c.[Id] = @CategoryId AND (
                  {Role} = N'System'
               OR ({Role} = N'Teacher' AND (c.[OwnerTeacherId] = {UserId} OR EXISTS (
                      SELECT 1 FROM [dbo].[BankShares] AS s
                      WHERE s.[TeacherId] = {UserId} AND s.[OwnerTeacherId] = c.[OwnerTeacherId] AND s.[Role] = 'Editor'
                        AND c.[Path] LIKE s.[CategoryPath] + '%'))));
        """,

        // Versions and tags (by bank question).
        """
        CREATE FUNCTION [Security].[fn_BankChildRead](@BankQuestionId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            FROM [dbo].[BankQuestions] AS q
            CROSS APPLY [Security].[fn_BankQuestionRead](q.[CategoryId])
            WHERE q.[Id] = @BankQuestionId;
        """,
        """
        CREATE FUNCTION [Security].[fn_BankChildWrite](@BankQuestionId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
            SELECT 1 AS Allowed
            FROM [dbo].[BankQuestions] AS q
            CROSS APPLY [Security].[fn_BankQuestionWrite](q.[CategoryId])
            WHERE q.[Id] = @BankQuestionId;
        """,

        """
        ALTER SECURITY POLICY [Security].[ApecShieldAccessPolicy]
            ADD FILTER PREDICATE [Security].[fn_BankCategoryRead]([OwnerTeacherId], [Path]) ON [dbo].[QuestionBankCategories],
            ADD BLOCK PREDICATE [Security].[fn_BankOwnerWrite]([OwnerTeacherId]) ON [dbo].[QuestionBankCategories] AFTER INSERT,
            ADD BLOCK PREDICATE [Security].[fn_BankOwnerWrite]([OwnerTeacherId]) ON [dbo].[QuestionBankCategories] AFTER UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_BankOwnerWrite]([OwnerTeacherId]) ON [dbo].[QuestionBankCategories] BEFORE UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_BankOwnerWrite]([OwnerTeacherId]) ON [dbo].[QuestionBankCategories] BEFORE DELETE,

            ADD FILTER PREDICATE [Security].[fn_BankShareRead]([OwnerTeacherId], [TeacherId]) ON [dbo].[BankShares],
            ADD BLOCK PREDICATE [Security].[fn_BankOwnerWrite]([OwnerTeacherId]) ON [dbo].[BankShares] AFTER INSERT,
            ADD BLOCK PREDICATE [Security].[fn_BankOwnerWrite]([OwnerTeacherId]) ON [dbo].[BankShares] AFTER UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_BankOwnerWrite]([OwnerTeacherId]) ON [dbo].[BankShares] BEFORE UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_BankOwnerWrite]([OwnerTeacherId]) ON [dbo].[BankShares] BEFORE DELETE,

            ADD FILTER PREDICATE [Security].[fn_BankQuestionRead]([CategoryId]) ON [dbo].[BankQuestions],
            ADD BLOCK PREDICATE [Security].[fn_BankQuestionWrite]([CategoryId]) ON [dbo].[BankQuestions] AFTER INSERT,
            ADD BLOCK PREDICATE [Security].[fn_BankQuestionWrite]([CategoryId]) ON [dbo].[BankQuestions] AFTER UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_BankQuestionWrite]([CategoryId]) ON [dbo].[BankQuestions] BEFORE UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_SystemOnly]([Id]) ON [dbo].[BankQuestions] BEFORE DELETE,

            ADD FILTER PREDICATE [Security].[fn_BankChildRead]([BankQuestionId]) ON [dbo].[BankQuestionVersions],
            ADD BLOCK PREDICATE [Security].[fn_BankChildWrite]([BankQuestionId]) ON [dbo].[BankQuestionVersions] AFTER INSERT,
            ADD BLOCK PREDICATE [Security].[fn_SystemOnly]([Id]) ON [dbo].[BankQuestionVersions] BEFORE UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_SystemOnly]([Id]) ON [dbo].[BankQuestionVersions] BEFORE DELETE,

            ADD FILTER PREDICATE [Security].[fn_BankChildRead]([BankQuestionId]) ON [dbo].[BankQuestionTags],
            ADD BLOCK PREDICATE [Security].[fn_BankChildWrite]([BankQuestionId]) ON [dbo].[BankQuestionTags] AFTER INSERT,
            ADD BLOCK PREDICATE [Security].[fn_BankChildWrite]([BankQuestionId]) ON [dbo].[BankQuestionTags] AFTER UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_BankChildWrite]([BankQuestionId]) ON [dbo].[BankQuestionTags] BEFORE DELETE,

            ADD FILTER PREDICATE [Security].[fn_TestContentRead]([TestId]) ON [dbo].[TestDrawRules],
            ADD BLOCK PREDICATE [Security].[fn_TestContentWrite]([TestId]) ON [dbo].[TestDrawRules] AFTER INSERT,
            ADD BLOCK PREDICATE [Security].[fn_TestContentWrite]([TestId]) ON [dbo].[TestDrawRules] AFTER UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_TestContentWrite]([TestId]) ON [dbo].[TestDrawRules] BEFORE UPDATE,
            ADD BLOCK PREDICATE [Security].[fn_TestContentWrite]([TestId]) ON [dbo].[TestDrawRules] BEFORE DELETE;
        """,
    ];

    public static IReadOnlyList<string> Down { get; } =
    [
        """
        ALTER SECURITY POLICY [Security].[ApecShieldAccessPolicy]
            DROP FILTER PREDICATE ON [dbo].[QuestionBankCategories],
            DROP BLOCK PREDICATE ON [dbo].[QuestionBankCategories] AFTER INSERT,
            DROP BLOCK PREDICATE ON [dbo].[QuestionBankCategories] AFTER UPDATE,
            DROP BLOCK PREDICATE ON [dbo].[QuestionBankCategories] BEFORE UPDATE,
            DROP BLOCK PREDICATE ON [dbo].[QuestionBankCategories] BEFORE DELETE,
            DROP FILTER PREDICATE ON [dbo].[BankShares],
            DROP BLOCK PREDICATE ON [dbo].[BankShares] AFTER INSERT,
            DROP BLOCK PREDICATE ON [dbo].[BankShares] AFTER UPDATE,
            DROP BLOCK PREDICATE ON [dbo].[BankShares] BEFORE UPDATE,
            DROP BLOCK PREDICATE ON [dbo].[BankShares] BEFORE DELETE,
            DROP FILTER PREDICATE ON [dbo].[BankQuestions],
            DROP BLOCK PREDICATE ON [dbo].[BankQuestions] AFTER INSERT,
            DROP BLOCK PREDICATE ON [dbo].[BankQuestions] AFTER UPDATE,
            DROP BLOCK PREDICATE ON [dbo].[BankQuestions] BEFORE UPDATE,
            DROP BLOCK PREDICATE ON [dbo].[BankQuestions] BEFORE DELETE,
            DROP FILTER PREDICATE ON [dbo].[BankQuestionVersions],
            DROP BLOCK PREDICATE ON [dbo].[BankQuestionVersions] AFTER INSERT,
            DROP BLOCK PREDICATE ON [dbo].[BankQuestionVersions] BEFORE UPDATE,
            DROP BLOCK PREDICATE ON [dbo].[BankQuestionVersions] BEFORE DELETE,
            DROP FILTER PREDICATE ON [dbo].[BankQuestionTags],
            DROP BLOCK PREDICATE ON [dbo].[BankQuestionTags] AFTER INSERT,
            DROP BLOCK PREDICATE ON [dbo].[BankQuestionTags] AFTER UPDATE,
            DROP BLOCK PREDICATE ON [dbo].[BankQuestionTags] BEFORE DELETE,
            DROP FILTER PREDICATE ON [dbo].[TestDrawRules],
            DROP BLOCK PREDICATE ON [dbo].[TestDrawRules] AFTER INSERT,
            DROP BLOCK PREDICATE ON [dbo].[TestDrawRules] AFTER UPDATE,
            DROP BLOCK PREDICATE ON [dbo].[TestDrawRules] BEFORE UPDATE,
            DROP BLOCK PREDICATE ON [dbo].[TestDrawRules] BEFORE DELETE;
        """,
        "DROP FUNCTION IF EXISTS [Security].[fn_BankChildWrite];",
        "DROP FUNCTION IF EXISTS [Security].[fn_BankChildRead];",
        "DROP FUNCTION IF EXISTS [Security].[fn_BankQuestionWrite];",
        "DROP FUNCTION IF EXISTS [Security].[fn_BankQuestionRead];",
        "DROP FUNCTION IF EXISTS [Security].[fn_BankShareRead];",
        "DROP FUNCTION IF EXISTS [Security].[fn_BankOwnerWrite];",
        "DROP FUNCTION IF EXISTS [Security].[fn_BankCategoryRead];",
    ];
}
