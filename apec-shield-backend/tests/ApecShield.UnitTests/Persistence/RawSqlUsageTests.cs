using System.Text.RegularExpressions;

namespace ApecShield.UnitTests.Persistence;

/// <summary>
/// Raw SQL rule (ENGINEERING_STANDARDS, security control #01): only the interpolated, parameterized
/// APIs (<c>FromSql</c>, <c>ExecuteSql</c>, <c>SqlQuery</c>) may be used. The <c>*Raw</c> variants accept
/// concatenated strings and are banned from production code.
/// </summary>
public sealed partial class RawSqlUsageTests
{
    [Fact]
    public void ProductionCode_DoesNotUseRawSqlApis()
    {
        var src = Path.Combine(FindRepositoryRoot(), "src");
        var offenders = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(path => RawSqlApi().IsMatch(File.ReadAllText(path)))
            .Select(path => Path.GetRelativePath(src, path))
            .ToList();

        offenders.ShouldBeEmpty();
    }

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "apec-shield-backend.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    [GeneratedRegex(@"\b(FromSqlRaw|ExecuteSqlRaw|ExecuteSqlRawAsync|SqlQueryRaw)\s*[<(]", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex RawSqlApi();
}
