using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Files;
using ApecShield.Application.Features.Interop;
using ApecShield.Domain.Bank;
using ApecShield.Domain.Questions;
using ApecShield.Infrastructure.Bank;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Interop;

/// <inheritdoc cref="IQuestionInteropService"/>
internal sealed class QuestionInteropService(
    ApecShieldDbContext db,
    IBankAccessPolicy access,
    ImportPreparer preparer,
    BankExportReader exports,
    BankMapper mapper,
    IQuestionImageService images,
    TimeProvider time,
    IAuditLogger audit) : IQuestionInteropService
{
    public const string NothingToImportCode = "IMPORT_NOTHING_TO_IMPORT";
    public const string ExportTooLargeCode = "EXPORT_TOO_LARGE";

    public async Task<Result<ImportPreviewDto>> PreviewAsync(QuestionFormat format, Stream content, long length, CancellationToken cancellationToken)
    {
        var prepared = await preparer.PrepareAsync(format, content, length, cancellationToken);
        if (!prepared.IsSuccess)
        {
            return prepared.Error;
        }

        var items = prepared.Value.Select(ToPreview).ToList();
        return new ImportPreviewDto(format, items.Count,
            items.Count(i => i.Status == ImportItemStatus.Ok),
            items.Count(i => i.Status == ImportItemStatus.ConvertedWithLoss),
            items.Count(i => i.Status == ImportItemStatus.Unsupported),
            items);
    }

    public async Task<Result<ImportResultDto>> ImportAsync(QuestionFormat format, Stream content, long length, Guid categoryId,
        bool createSubcategories, CancellationToken cancellationToken)
    {
        if (!await access.EditableCategories().AnyAsync(c => c.Id == categoryId, cancellationToken))
        {
            return Error.NotFound(BankCategoryService.NotFoundCode);
        }

        var prepared = await preparer.PrepareAsync(format, content, length, cancellationToken);
        if (!prepared.IsSuccess)
        {
            return prepared.Error;
        }

        var candidates = prepared.Value.Where(c => c.CanImport).ToList();
        if (candidates.Count == 0)
        {
            return Error.Validation(NothingToImportCode, detail: "The file has no question that can be imported.");
        }

        // Images go through the image pipeline first (it saves its own rows); questions then go in one transaction.
        var contents = new List<(ImportCandidate Candidate, QuestionContent Content)>();
        foreach (var candidate in candidates)
        {
            contents.Add((candidate, await WithImageAsync(candidate, cancellationToken)));
        }

        var skipped = prepared.Value.Count - candidates.Count;
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(() => SaveAsync(format, categoryId, createSubcategories, contents, skipped, cancellationToken));
    }

    public async Task<Result<ExportFileDto>> ExportAsync(Guid categoryId, bool includeSubcategories, QuestionFormat format,
        CancellationToken cancellationToken)
    {
        var root = await access.ReadableCategories().AsNoTracking().SingleOrDefaultAsync(c => c.Id == categoryId, cancellationToken);
        if (root is null)
        {
            return Error.NotFound(BankCategoryService.NotFoundCode);
        }

        var converter = preparer.Converter(format);
        if (!converter.CanExport)
        {
            return Error.Validation(InteropCodes.ExportNotSupported, detail: $"{format} is an import-only format.");
        }

        var questions = await exports.ReadAsync(root, includeSubcategories, cancellationToken);
        if (questions is null)
        {
            return Error.Validation(ExportTooLargeCode, detail: $"At most {BankExportReader.MaxQuestions} questions per export.");
        }

        var file = converter.Export(questions);
        audit.Add(AuditActions.BankExported, "QuestionBankCategory", root.Id.ToString(),
            new { format, includeSubcategories, exported = questions.Count - file.Skipped, skipped = file.Skipped });
        await db.SaveChangesAsync(cancellationToken);
        return new ExportFileDto(file.Content, file.ContentType ?? converter.ContentType,
            FileName(root.Name) + (file.FileExtension ?? converter.FileExtension), questions.Count - file.Skipped, file.Skipped);
    }

    private async Task<Result<ImportResultDto>> SaveAsync(QuestionFormat format, Guid categoryId, bool createSubcategories,
        List<(ImportCandidate Candidate, QuestionContent Content)> contents, int skipped, CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var root = await access.EditableCategories().SingleAsync(c => c.Id == categoryId, cancellationToken);
        var folders = new ImportFolders(db, access, root, createSubcategories);
        var now = time.GetUtcNow();
        var ids = new List<Guid>(contents.Count);
        foreach (var (candidate, content) in contents)
        {
            var category = await folders.ResolveAsync(candidate.CategoryPath, cancellationToken);
            var (question, version) = BankQuestion.Create(category, content, mapper.SearchText(content), candidate.Tags,
                access.TeacherId, now);
            db.BankQuestions.Add(question);
            db.BankQuestionVersions.Add(version);
            ids.Add(question.Id);
        }

        audit.Add(AuditActions.BankImported, "QuestionBankCategory", root.Id.ToString(),
            new { format, imported = ids.Count, skipped, categoriesCreated = folders.Created });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new ImportResultDto(ids.Count, skipped, folders.Created, ids);
    }

    /// <summary>Uploads the item's image; an image the pipeline rejects is left out (the question is still imported).</summary>
    private async Task<QuestionContent> WithImageAsync(ImportCandidate candidate, CancellationToken cancellationToken)
    {
        var content = candidate.Content!;
        if (candidate.Image is not { } image)
        {
            return content;
        }

        using var stream = new MemoryStream(image.Bytes, writable: false);
        var uploaded = await images.UploadAsync(stream, image.FileName, image.Bytes.Length, cancellationToken);
        if (!uploaded.IsSuccess)
        {
            return content with { ImageAltText = null };
        }

        // Without usable alternative text the question gets a placeholder; publishing stays blocked until it is replaced.
        return content with
        {
            ImageFileId = uploaded.Value.Id,
            ImageAltText = QuestionImageRules.IsUsable(content.ImageAltText) ? content.ImageAltText : QuestionImageRules.AltTextPlaceholder,
        };
    }

    private ImportPreviewItemDto ToPreview(ImportCandidate c)
    {
        if (!c.CanImport)
        {
            return new ImportPreviewItemDto(c.Index, c.Title, c.Type, ImportItemStatus.Unsupported, [c.Reason ?? InteropCodes.ParseError], null, null);
        }

        var status = c.Notes.Count == 0 ? ImportItemStatus.Ok : ImportItemStatus.ConvertedWithLoss;
        var path = c.CategoryPath.Count == 0 ? null : string.Join('/', c.CategoryPath);
        return new ImportPreviewItemDto(c.Index, c.Title, c.Type, status, c.Notes, path, mapper.Preview(c.Content!.Text));
    }

    /// <summary>A download name from the category name: letters (Cyrillic included), digits, '-' and '_'.</summary>
    private static string FileName(string name)
    {
        var safe = new string(name.Select(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_' ? ch : '_').ToArray()).Trim('_');
        return safe.Length == 0 ? "questions" : safe[..Math.Min(safe.Length, 80)];
    }
}
