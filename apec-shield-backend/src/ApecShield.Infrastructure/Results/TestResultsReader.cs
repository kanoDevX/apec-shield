using ApecShield.Application.Common.Paging;
using ApecShield.Application.Features.Results;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Integrity;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Results;

/// <summary>
/// Builds the result rows of one test: every assigned student (and anyone who attempted it and was
/// unassigned later), each with their latest counted attempt and its latest integrity report. A test
/// has at most a few hundred students, so filtering, sorting and paging run in memory after three
/// set-based queries. Also used by statistics and export.
/// </summary>
internal sealed class TestResultsReader(ApecShieldDbContext db, OwnedContent owned)
{
    public async Task<TestResultsSource?> LoadAsync(Guid testId, CancellationToken cancellationToken)
    {
        var test = await owned.Tests().AsNoTracking()
            .Where(t => t.Id == testId)
            .Select(t => new { t.Id, t.ModuleId, t.Title, t.PassingPercent })
            .SingleOrDefaultAsync(cancellationToken);
        if (test is null)
        {
            return null;
        }

        var attempts = await db.Attempts.AsNoTracking()
            .Where(a => a.TestId == testId)
            .Select(a => new AttemptFacts(a.Id, a.StudentId, a.AttemptNumber, a.Status, a.StartedAt, a.EndedAt, a.SubmittedAt,
                a.Score, a.MaxScore, a.Percent, a.GradingStatus, a.ViolationCount, a.WarningCount, a.CheatingSuspected,
                a.RestoreCount, a.TimeMultiplier, a.AccommodationMinutes, a.HasOverride))
            .ToListAsync(cancellationToken);

        var studentIds = attempts.Select(a => a.StudentId).Distinct().ToList();
        var students = await db.Users.AsNoTracking()
            .Where(u => db.ModuleStudents.Any(ms => ms.ModuleId == test.ModuleId && ms.StudentId == u.Id) || studentIds.Contains(u.Id))
            .Select(u => new StudentFacts(u.Id, u.FullName, u.UserName ?? string.Empty,
                db.ModuleStudents.Any(ms => ms.ModuleId == test.ModuleId && ms.StudentId == u.Id)))
            .ToListAsync(cancellationToken);

        var reports = await db.IntegrityReports.AsNoTracking()
            .Where(r => r.TestId == testId && r.Kind == IntegrityReportKind.Attempt && r.AttemptId != null)
            .Select(r => new { AttemptId = r.AttemptId!.Value, r.RiskLevel, r.RiskScore, r.TeacherVerdict, r.GeneratedAt })
            .ToListAsync(cancellationToken);
        var latestReports = reports.GroupBy(r => r.AttemptId)
            .ToDictionary(g => g.Key, g => g.MaxBy(r => r.GeneratedAt)!);

        var rows = students.ConvertAll(student =>
        {
            var mine = attempts.Where(a => a.StudentId == student.Id).ToList();
            var counted = mine.Where(a => a.Status != AttemptStatus.Voided).ToList();
            var latest = counted.MaxBy(a => a.AttemptNumber);
            var report = latest is null ? null : latestReports.GetValueOrDefault(latest.Id);
            return new TestResultRowDto(
                student.Id, student.FullName, student.UserName, counted.Count,
                latest?.Id, latest?.AttemptNumber, latest?.Status, latest?.StartedAt, latest?.EndedAt,
                latest is null ? null : DurationSeconds(latest),
                latest?.Score, latest?.MaxScore, latest?.Percent,
                latest?.Percent is { } percent && latest.Status.IsFinished() ? percent >= test.PassingPercent : null,
                latest?.GradingStatus,
                latest?.ViolationCount ?? 0, latest?.WarningCount ?? 0, latest?.CheatingSuspected ?? false,
                mine.Sum(a => a.RestoreCount),
                report?.RiskLevel, report?.RiskScore, report?.TeacherVerdict,
                latest is null ? null : AttemptTerms.Label(latest.TimeMultiplier, latest.AccommodationMinutes, latest.HasOverride));
        });

        return new TestResultsSource(test.Id, test.Title, test.PassingPercent, students.Count(s => s.Assigned), rows, attempts);
    }

    public static TestResultsDto Page(TestResultsSource source, TestResultsQuery query)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(query);
        var filtered = Sort(Filter(source.Rows, query), query).ToList();
        var page = new PageRequest(query.Page, query.PageSize);
        var items = filtered.Skip(page.Skip).Take(page.SafePageSize).ToList();
        return new TestResultsDto(
            source.TestId,
            source.Title,
            source.PassingPercent,
            source.Assigned,
            source.Rows.Count(r => r.AttemptId is not null),
            source.Rows.Count(r => r.Status is { } s && s.IsFinished()),
            source.Rows.Count(r => r.GradingStatus == GradingStatus.PendingManual),
            new PagedResult<TestResultRowDto>(items, page.SafePage, page.SafePageSize, filtered.Count));
    }

    private static int? DurationSeconds(AttemptFacts attempt) =>
        (attempt.SubmittedAt ?? attempt.EndedAt) is { } end ? (int)Math.Max(0, (end - attempt.StartedAt).TotalSeconds) : null;

    private static IEnumerable<TestResultRowDto> Filter(IEnumerable<TestResultRowDto> rows, TestResultsQuery query)
    {
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            rows = rows.Where(r => r.FullName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || r.UserName.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        if (string.Equals(query.Status, TestResultsQuery.NotStarted, StringComparison.OrdinalIgnoreCase))
        {
            rows = rows.Where(r => r.Status is null);
        }
        else if (Enum.TryParse<AttemptStatus>(query.Status, ignoreCase: true, out var status))
        {
            rows = rows.Where(r => r.Status == status);
        }

        if (query.Risk is { } risk)
        {
            rows = rows.Where(r => r.RiskLevel == risk);
        }

        if (query.Flagged is { } flagged)
        {
            rows = rows.Where(r => r.Flagged == flagged);
        }

        return rows;
    }

    private static IOrderedEnumerable<TestResultRowDto> Sort(IEnumerable<TestResultRowDto> rows, TestResultsQuery query)
    {
        Func<TestResultRowDto, object?> key = query.Sort?.ToUpperInvariant() switch
        {
            "SCORE" => r => r.Percent,
            "STARTEDAT" => r => r.StartedAt,
            "DURATION" => r => r.DurationSeconds,
            "VIOLATIONS" => r => r.ViolationCount,
            "RISK" => r => r.RiskScore,
            _ => r => r.FullName,
        };
        var ordered = query.Descending ? rows.OrderByDescending(key) : rows.OrderBy(key);
        return ordered.ThenBy(r => r.FullName, StringComparer.CurrentCulture).ThenBy(r => r.UserName, StringComparer.Ordinal);
    }
}
