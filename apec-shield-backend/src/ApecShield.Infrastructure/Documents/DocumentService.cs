using System.Security.Cryptography;
using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Options;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Documents;
using ApecShield.Application.Features.Files;
using ApecShield.Application.Features.Settings;
using ApecShield.Domain.Documents;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Documents.Pdf;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Persistence.Security;
using ApecShield.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Documents;

/// <summary>
/// Issues the official PDFs (F12): renders, hashes (SHA-256) and stores each for 30 days, with a QR code to the public
/// verification endpoint. Verification answers only whether the document is genuine, its type and issue date.
/// </summary>
internal sealed class DocumentService(
    ApecShieldDbContext db,
    DocumentDataLoader loader,
    IncidentDataLoader incidents,
    ICurrentUser currentUser,
    IOptions<CollegeOptions> college,
    ISystemSettings settings,
    TimeProvider time,
    IAuditLogger audit,
    IServiceScopeFactory scopes) : IDocumentService
{
    public const string PdfContentType = "application/pdf";
    private const string Entity = "Document";

    public async Task<Result<FileDownload>> ExamRecordSheetAsync(Guid testId, string language, CancellationToken cancellationToken)
    {
        var loaded = await loader.ExamRecordAsync(testId, cancellationToken);
        if (!loaded.IsSuccess)
        {
            return loaded.Error;
        }

        var (module, test, data) = loaded.Value;
        return await IssueAsync(DocumentKind.ExamRecordSheet, new DocumentSubject(module.Id, test.Id), language,
            (stamp, text) => ExamRecordSheetPdf.Render(data, stamp, text), cancellationToken);
    }

    public async Task<Result<FileDownload>> StudentResultSheetAsync(Guid moduleId, Guid studentId, Guid? testId, string language,
        CancellationToken cancellationToken)
    {
        var loaded = await loader.StudentSheetAsync(moduleId, studentId, testId, cancellationToken);
        if (!loaded.IsSuccess)
        {
            return loaded.Error;
        }

        var (module, data) = loaded.Value;
        return await IssueAsync(DocumentKind.StudentResultSheet, new DocumentSubject(module.Id, testId, studentId), language,
            (stamp, text) => StudentResultSheetPdf.Render(data, stamp, text), cancellationToken);
    }

    public async Task<Result<FileDownload>> IncidentReportAsync(Guid attemptId, string language, CancellationToken cancellationToken)
    {
        var text = DocumentText.For(language);
        var loaded = await incidents.LoadAsync(attemptId, text, cancellationToken);
        if (!loaded.IsSuccess)
        {
            return loaded.Error;
        }

        var (module, attempt, data) = loaded.Value;
        return await IssueAsync(DocumentKind.IncidentReport,
            new DocumentSubject(module.Id, attempt.TestId, attempt.StudentId, attempt.Id), language,
            (stamp, t) => IncidentReportPdf.Render(data, stamp, t), cancellationToken);
    }

    public async Task<Result<FileDownload>> DownloadAsync(Guid documentId, CancellationToken cancellationToken)
    {
        var document = await db.IssuedDocuments.AsNoTracking()
            .Where(d => d.Id == documentId && loader.Modules.Any(m => m.Id == d.ModuleId))
            .SingleOrDefaultAsync(cancellationToken);
        if (document is null)
        {
            return Error.NotFound(DocumentErrors.NotFoundCode);
        }

        if (document.Content is null || document.ExpiresAt <= time.GetUtcNow())
        {
            return Error.Conflict(DocumentErrors.ExpiredCode);
        }

        return new FileDownload(new MemoryStream(document.Content, writable: false), PdfContentType, $"{document.Number}.pdf");
    }

    public async Task<DocumentVerificationDto> VerifyAsync(Guid documentId, CancellationToken cancellationToken)
    {
        // Anonymous: the record is read under the System session and only genuineness, type and date are revealed.
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SystemSessionScope>().Activate();
        var system = scope.ServiceProvider.GetRequiredService<ApecShieldDbContext>();
        var found = await system.IssuedDocuments.AsNoTracking().Where(d => d.Id == documentId)
            .Select(d => new { d.Kind, d.IssuedAt }).SingleOrDefaultAsync(cancellationToken);
        return found is null ? new DocumentVerificationDto(false, null, null) : new DocumentVerificationDto(true, found.Kind, found.IssuedAt);
    }

    private async Task<Result<FileDownload>> IssueAsync(DocumentKind kind, DocumentSubject subject, string language,
        Func<DocumentStamp, DocumentText, byte[]> render, CancellationToken cancellationToken)
    {
        var text = DocumentText.For(language);
        var issuerId = currentUser.RequiredUserId();
        var issuer = await db.Users.AsNoTracking().Where(u => u.Id == issuerId).Select(u => u.FullName).SingleOrDefaultAsync(cancellationToken)
            ?? string.Empty;
        var document = IssuedDocument.Reserve(kind, subject, text.Language, issuerId, time.GetUtcNow());
        var options = college.Value;
        var stamp = new DocumentStamp(await settings.CollegeNameAsync(options, cancellationToken), document.Number,
            VerifyUrl(options.PlatformUrl, document.Id), document.IssuedAt, issuer, await settings.TimeZoneAsync(options, cancellationToken));
        var content = render(stamp, text);
        var sha256 = Convert.ToHexStringLower(SHA256.HashData(content));
        document.Attach(content, sha256);
        db.IssuedDocuments.Add(document);
        audit.Add(AuditActions.DocumentIssued, Entity, document.Id.ToString(), new
        {
            kind = kind.ToString(), document.Number, document.ModuleId, document.TestId, document.StudentId, document.AttemptId,
            document.Language, sha256,
        });
        await db.SaveChangesAsync(cancellationToken);
        return new FileDownload(new MemoryStream(content, writable: false), PdfContentType, $"{document.Number}.pdf");
    }

    public static string VerifyUrl(string platformUrl, Guid documentId) =>
        $"{platformUrl.TrimEnd('/')}/api/v1/documents/verify/{documentId}";
}
