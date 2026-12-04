using ApecShield.Domain.Bank;
using ApecShield.Infrastructure.Bank;
using ApecShield.Infrastructure.Files;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Interop;

/// <summary>
/// Loads the current versions of the non-archived questions of a readable category (and optionally its subtree) as
/// portable questions, with category paths relative to that category and image bytes from storage.
/// </summary>
internal sealed class BankExportReader(ApecShieldDbContext db, IBankAccessPolicy access, IFileStorage storage)
{
    public const int MaxQuestions = 2000;

    /// <summary>The questions in category-path order, or <c>null</c> when there are more than <see cref="MaxQuestions"/>.</summary>
    public async Task<List<PortableQuestion>?> ReadAsync(QuestionBankCategory root, bool includeSubcategories, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(root);
        var categories = await access.Subtree(root, includeSubcategories).AsNoTracking()
            .Select(c => new { c.Id, c.Name, c.Path })
            .ToListAsync(cancellationToken);
        var names = categories.ToDictionary(c => c.Id, c => c.Name);
        var paths = categories.ToDictionary(c => c.Id, c => RelativePath(c.Path, root, names));
        var categoryIds = categories.Select(c => c.Id).ToList();

        var rows = await access.ReadableQuestions().AsNoTracking()
            .Where(q => categoryIds.Contains(q.CategoryId) && !q.IsArchived)
            .Join(access.ReadableVersions(), q => q.CurrentVersionId, v => v.Id, (q, v) => new { Question = q, Version = v })
            .Take(MaxQuestions + 1)
            .ToListAsync(cancellationToken);
        if (rows.Count > MaxQuestions)
        {
            return null;
        }

        var images = await ImagesAsync(rows.Select(r => r.Version.ImageFileId), cancellationToken);
        return rows
            .OrderBy(r => paths[r.Question.CategoryId] ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(r => r.Question.Id)
            .Select(r => new PortableQuestion(
                r.Version.Type,
                r.Version.Text,
                r.Version.Points,
                r.Version.Difficulty,
                r.Version.Options,
                r.Version.AnswerKey,
                r.Version.Explanation,
                r.Question.Tags.Select(t => t.Value).ToList() is { Count: > 0 } tags ? tags : null,
                paths[r.Question.CategoryId],
                r.Version.ImageFileId is { } fileId && images.TryGetValue(fileId, out var image)
                    ? image with { AltText = r.Version.ImageAltText }
                    : null,
                TimeLimitSeconds: r.Version.TimeLimitSeconds))
            .ToList();
    }

    /// <summary>Names below the export root, joined with <c>/</c>; <c>null</c> for the root itself.</summary>
    private static string? RelativePath(string path, QuestionBankCategory root, Dictionary<Guid, string> names)
    {
        var below = path[root.Path.Length..].Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(id => Guid.TryParseExact(id, "N", out var guid) && names.TryGetValue(guid, out var name) ? name.Replace('/', '-') : null)
            .ToList();
        return below.Count == 0 || below.Contains(null) ? null : string.Join('/', below);
    }

    private async Task<Dictionary<Guid, PortableImage>> ImagesAsync(IEnumerable<Guid?> fileIds, CancellationToken cancellationToken)
    {
        var ids = fileIds.OfType<Guid>().Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        var files = await db.StoredFiles.AsNoTracking().Where(f => ids.Contains(f.Id))
            .Select(f => new { f.Id, f.StoredName })
            .ToListAsync(cancellationToken);
        var result = new Dictionary<Guid, PortableImage>();
        foreach (var file in files)
        {
            await using var stream = storage.OpenRead(file.StoredName);
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, cancellationToken);
            result[file.Id] = new PortableImage("image" + Path.GetExtension(file.StoredName), buffer.ToArray(), null);
        }

        return result;
    }
}
