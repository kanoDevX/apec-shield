using System.Globalization;
using System.Text.Json;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Results;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Integrity;
using ApecShield.Domain.Modules;
using ApecShield.Infrastructure.Documents.Pdf;
using ApecShield.Infrastructure.Gradebook;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Documents;

/// <summary>Loads the violation incident report of one attempt: its timeline, the advisory AI analysis and the verdict.</summary>
internal sealed class IncidentDataLoader(ApecShieldDbContext db, DocumentDataLoader documents, GradebookReader reader)
{
    public async Task<Result<(Module Module, Attempt Attempt, IncidentData Data)>> LoadAsync(Guid attemptId, DocumentText text,
        CancellationToken cancellationToken)
    {
        var attempt = await db.Attempts.AsNoTracking().SingleOrDefaultAsync(a => a.Id == attemptId && !a.IsPractice, cancellationToken);
        var test = attempt is null ? null : await documents.VisibleTestAsync(attempt.TestId, cancellationToken);
        if (attempt is null || test is null)
        {
            return Error.NotFound(ResultsErrors.AttemptNotFoundCode);
        }

        var module = await documents.Modules.AsNoTracking().SingleAsync(m => m.Id == test.ModuleId, cancellationToken);
        var student = (await reader.StudentsAsync(module.Id, cancellationToken)).Find(s => s.Id == attempt.StudentId);
        var user = student is null
            ? await db.Users.AsNoTracking().Where(u => u.Id == attempt.StudentId)
                .Select(u => new { u.FullName, UserName = u.UserName! }).SingleAsync(cancellationToken)
            : new { student.FullName, student.UserName };
        var report = await db.IntegrityReports.AsNoTracking()
            .Where(r => r.AttemptId == attemptId && r.Kind == IntegrityReportKind.Attempt)
            .OrderByDescending(r => r.GeneratedAt).FirstOrDefaultAsync(cancellationToken);
        var data = new IncidentData(user.FullName, user.UserName, student?.GroupName, $"{module.Code} — {module.SubjectName}", test.Title,
            attempt.AttemptNumber, StatusOf(attempt), attempt.EndedReason, attempt.StartedAt, attempt.EndedAt, attempt.ViolationCount,
            await TimelineAsync(attempt, text, cancellationToken), Ai(report), report?.TeacherVerdict ?? TeacherVerdict.None,
            report?.TeacherNote);
        return (module, attempt, data);
    }

    /// <summary>The signal codes (with severity) of a stored analysis; malformed JSON gives no signals.</summary>
    public static IReadOnlyList<string> Signals(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            return document.RootElement.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object)
                .Select(e => (Code: Property(e, "code"), Severity: Property(e, "severity")))
                .Where(s => s.Code is not null)
                .Select(s => s.Severity is null ? s.Code! : $"{s.Code} ({s.Severity})").ToList();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static string? Property(JsonElement element, string name)
    {
        var property = element.EnumerateObject().FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        return property.Value.ValueKind switch
        {
            JsonValueKind.String => property.Value.GetString(),
            JsonValueKind.Number => property.Value.GetRawText(),
            _ => null,
        };
    }

    private static AiIntegritySummary? Ai(IntegrityReport? report) => report is null
        ? null
        : new AiIntegritySummary(report.RiskLevel, report.RiskScore, report.SummaryText, Signals(report.SignalsJson), report.GeneratedAt);

    private static RecordStatus StatusOf(Attempt attempt)
    {
        if (attempt.Status.IsActive())
        {
            return RecordStatus.InProgress;
        }

        if (attempt.Status.IsTerminated())
        {
            return RecordStatus.Terminated;
        }

        return attempt.GradingStatus == GradingStatus.PendingManual ? RecordStatus.Pending : RecordStatus.Completed;
    }

    private async Task<IReadOnlyList<TimelineEntry>> TimelineAsync(Attempt attempt, DocumentText text, CancellationToken cancellationToken)
    {
        var entries = new List<TimelineEntry> { new(attempt.StartedAt, text[DocumentText.EventStart], null) };
        var violations = await db.ViolationEvents.AsNoTracking().Where(v => v.AttemptId == attempt.Id)
            .OrderBy(v => v.ServerTimestamp).ToListAsync(cancellationToken);
        entries.AddRange(violations.Select(v => new TimelineEntry(v.ServerTimestamp, text.Of("Violation", v.Type),
            v.DurationMs is { } ms
                ? string.Create(CultureInfo.InvariantCulture, $"{text.Of("Action", v.ActionTaken)} · {ms / 1000m:0.#} s")
                : text.Of("Action", v.ActionTaken))));
        var restorations = await db.AccessRestorations.AsNoTracking().Where(r => r.AttemptId == attempt.Id)
            .OrderBy(r => r.CreatedAt).ToListAsync(cancellationToken);
        entries.AddRange(restorations.Select(r => new TimelineEntry(r.CreatedAt, text[DocumentText.EventRestore],
            string.Create(CultureInfo.InvariantCulture, $"{text.Of("Restore", r.Mode)}, +{r.ExtraMinutes} min · {r.Reason}"))));
        if (attempt.EndedAt is { } ended)
        {
            entries.Add(new TimelineEntry(ended, text[DocumentText.EventEnd], attempt.EndedReason));
        }

        return entries.OrderBy(e => e.At).ToList();
    }
}
