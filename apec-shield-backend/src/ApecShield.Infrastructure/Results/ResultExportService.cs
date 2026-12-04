using System.Globalization;
using System.Text;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Export;
using ApecShield.Application.Features.Files;
using ApecShield.Application.Features.Results;
using ApecShield.Application.Features.Statistics;
using ApecShield.Infrastructure.Exam;
using ApecShield.Infrastructure.Persistence;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Results;

/// <summary>
/// Results export as an Excel workbook (Results, Questions, Violations) or a CSV of the Results table.
/// Every text cell goes through <see cref="SpreadsheetText.Neutralise"/>; numbers and dates are written
/// as typed values. The file is built in memory (a test has at most a few hundred rows) and streamed.
/// </summary>
internal sealed class ResultExportService(
    ApecShieldDbContext db,
    TestResultsReader results,
    ITestStatisticsService statistics,
    IAuditLogger audit,
    ExamClock clock) : IResultExportService
{
    public const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public const string CsvContentType = "text/csv; charset=utf-8";

    public async Task<Result<FileDownload>> ExportAsync(Guid testId, ExportFormat format, string language,
        CancellationToken cancellationToken)
    {
        var source = await results.LoadAsync(testId, cancellationToken);
        if (source is null)
        {
            return ResultsErrors.TestNotFound;
        }

        var labels = ExportLabels.For(language);
        var rows = source.Rows.OrderBy(r => r.FullName, StringComparer.CurrentCulture).ToList();
        var date = DateOnly.FromDateTime(clock.Now.UtcDateTime);
        Stream content;
        if (format == ExportFormat.Csv)
        {
            content = Csv(rows, labels);
        }
        else
        {
            var stats = await statistics.GetTestAsync(testId, includePractice: false, cancellationToken);
            var violations = await ViolationsAsync(testId, cancellationToken);
            content = Workbook(rows, stats.IsSuccess ? stats.Value.Items : [], violations, labels);
        }

        await audit.WriteAsync(AuditActions.TestResultsExported, "Test", testId.ToString(),
            new { Format = format.ToString(), Language = language, Rows = rows.Count }, cancellationToken: cancellationToken);
        var extension = format == ExportFormat.Csv ? "csv" : "xlsx";
        return new FileDownload(content, format == ExportFormat.Csv ? CsvContentType : XlsxContentType,
            SpreadsheetText.FileName(source.Title, date, extension));
    }

    private static MemoryStream Workbook(List<TestResultRowDto> rows, IReadOnlyList<ItemStatisticsDto> items,
        List<ViolationRow> violations, ExportLabels labels)
    {
        using var workbook = new XLWorkbook();
        var results = Sheet(workbook, labels.ResultsSheet, labels.Results);
        for (var i = 0; i < rows.Count; i++)
        {
            WriteResultRow(results.Row(i + 2), rows[i], labels);
        }

        var questions = Sheet(workbook, labels.QuestionsSheet, labels.Questions);
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var row = questions.Row(i + 2);
            row.Cell(1).Value = item.OrderIndex + 1;
            Text(row.Cell(2), PlainText(item.Text));
            Text(row.Cell(3), item.Type.ToString());
            row.Cell(4).Value = item.MaxPoints;
            row.Cell(5).Value = item.Served;
            row.Cell(6).Value = item.Answered;
            row.Cell(7).Value = item.Difficulty;
            row.Cell(8).Value = item.Discrimination;
            row.Cell(9).Value = item.PointBiserial;
            row.Cell(10).Value = item.AverageTimeMs is { } ms ? Math.Round(ms / 1000m, 1) : (decimal?)null;
            Text(row.Cell(11), item.MostCommonWrongAnswer);
            Text(row.Cell(12), item.NeedsReview ? string.Join(", ", item.ReviewReasons) : string.Empty);
        }

        var sheet = Sheet(workbook, labels.ViolationsSheet, labels.Violations);
        for (var i = 0; i < violations.Count; i++)
        {
            var violation = violations[i];
            var row = sheet.Row(i + 2);
            Text(row.Cell(1), violation.FullName);
            Text(row.Cell(2), violation.UserName);
            row.Cell(3).Value = violation.AttemptNumber;
            row.Cell(4).Value = violation.At.UtcDateTime;
            Text(row.Cell(5), violation.Type);
            Text(row.Cell(6), violation.Action);
            row.Cell(7).Value = violation.DurationMs;
        }

        foreach (var ws in workbook.Worksheets)
        {
            ws.Columns().AdjustToContents(1, Math.Min(ws.LastRowUsed()?.RowNumber() ?? 1, 200), 8, 60);
        }

        var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;
        return stream;
    }

    private static void WriteResultRow(IXLRow row, TestResultRowDto r, ExportLabels labels)
    {
        Text(row.Cell(1), r.FullName);
        Text(row.Cell(2), r.UserName);
        row.Cell(3).Value = r.AttemptNumber;
        Text(row.Cell(4), r.Status?.ToString() ?? "NotStarted");
        row.Cell(5).Value = r.StartedAt?.UtcDateTime;
        row.Cell(6).Value = r.EndedAt?.UtcDateTime;
        row.Cell(7).Value = r.DurationSeconds is { } seconds ? Math.Round(seconds / 60m, 1) : (decimal?)null;
        row.Cell(8).Value = r.Score;
        row.Cell(9).Value = r.MaxScore;
        row.Cell(10).Value = r.Percent;
        Text(row.Cell(11), labels.YesNo(r.Passed));
        row.Cell(12).Value = r.ViolationCount;
        row.Cell(13).Value = r.WarningCount;
        Text(row.Cell(14), labels.YesNo(r.Flagged));
        row.Cell(15).Value = r.RestoreCount;
        Text(row.Cell(16), r.RiskLevel?.ToString());
        Text(row.Cell(17), r.Adjustment);
    }

    private static IXLWorksheet Sheet(XLWorkbook workbook, string name, IReadOnlyList<string> headers)
    {
        var sheet = workbook.Worksheets.Add(name);
        for (var i = 0; i < headers.Count; i++)
        {
            Text(sheet.Cell(1, i + 1), headers[i]);
        }

        var header = sheet.Row(1);
        header.Style.Font.Bold = true;
        sheet.SheetView.FreezeRows(1);
        sheet.Columns(1, headers.Count).Style.DateFormat.Format = "yyyy-mm-dd hh:mm:ss";
        return sheet;
    }

    /// <summary>Writes neutralised text as a string cell (never a formula).</summary>
    private static void Text(IXLCell cell, string? value) => cell.SetValue(SpreadsheetText.Neutralise(value));

    private static MemoryStream Csv(List<TestResultRowDto> rows, ExportLabels labels)
    {
        var builder = new StringBuilder();
        builder.AppendJoin(',', labels.Results.Select(SpreadsheetText.CsvField)).Append("\r\n");
        foreach (var r in rows)
        {
            string?[] fields =
            [
                r.FullName, r.UserName, Number(r.AttemptNumber), r.Status?.ToString() ?? "NotStarted", Date(r.StartedAt),
                Date(r.EndedAt), Number(r.DurationSeconds is { } s ? Math.Round(s / 60m, 1) : null), Number(r.Score),
                Number(r.MaxScore), Number(r.Percent), labels.YesNo(r.Passed), Number(r.ViolationCount), Number(r.WarningCount),
                labels.YesNo(r.Flagged), Number(r.RestoreCount), r.RiskLevel?.ToString(), r.Adjustment,
            ];
            builder.AppendJoin(',', fields.Select(SpreadsheetText.CsvField)).Append("\r\n");
        }

        // UTF-8 with BOM so Excel opens Cyrillic and Kazakh text correctly.
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(builder.ToString())).ToArray();
        return new MemoryStream(bytes, writable: false);
    }

    private static string? Number(decimal? value) => value?.ToString(CultureInfo.InvariantCulture);

    private static string? Number(int? value) => value?.ToString(CultureInfo.InvariantCulture);

    private static string? Date(DateTimeOffset? value) =>
        value?.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    /// <summary>Question text is sanitised HTML; the sheet gets plain text.</summary>
    private static string PlainText(string html) =>
        System.Net.WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Replace(html, "<[^>]+>", " ",
            System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(1))).Trim();

    private async Task<List<ViolationRow>> ViolationsAsync(Guid testId, CancellationToken cancellationToken)
    {
        var rows = await (
                from v in db.ViolationEvents.AsNoTracking()
                join a in db.Attempts on v.AttemptId equals a.Id
                join u in db.Users on a.StudentId equals u.Id
                where a.TestId == testId
                orderby u.FullName, a.AttemptNumber, v.ServerTimestamp
                select new { u.FullName, u.UserName, a.AttemptNumber, v.ServerTimestamp, v.Type, v.ActionTaken, v.DurationMs })
            .Take(50_000)
            .ToListAsync(cancellationToken);
        return rows.ConvertAll(v => new ViolationRow(v.FullName, v.UserName ?? string.Empty, v.AttemptNumber, v.ServerTimestamp,
            v.Type.ToString(), v.ActionTaken.ToString(), v.DurationMs));
    }

    private sealed record ViolationRow(string FullName, string UserName, int AttemptNumber, DateTimeOffset At, string Type,
        string Action, int? DurationMs);
}
