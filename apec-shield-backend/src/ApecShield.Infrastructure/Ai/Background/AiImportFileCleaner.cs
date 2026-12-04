using ApecShield.Domain.Files;
using ApecShield.Infrastructure.Files;
using ApecShield.Infrastructure.Options;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Ai.Background;

/// <summary>
/// Deletes uploaded AI import files after <c>ImportFileRetentionHours</c> (24 h): the blob first, then the metadata row
/// (jobs keep their result and lose only the file reference). A failure is retried on the next run.
/// </summary>
internal sealed class AiImportFileCleaner(
    ApecShieldDbContext db,
    IFileStorage storage,
    IOptions<AiServiceOptions> options,
    TimeProvider time)
{
    private const int BatchSize = 100;

    public async Task<int> CleanAsync(CancellationToken cancellationToken)
    {
        var cutoff = time.GetUtcNow().AddHours(-options.Value.ImportFileRetentionHours);
        var files = await db.StoredFiles.Where(f => f.Purpose == FilePurpose.AiImport && f.CreatedAt <= cutoff)
            .OrderBy(f => f.CreatedAt).Take(BatchSize).ToListAsync(cancellationToken);
        foreach (var file in files)
        {
            try
            {
                await storage.DeleteAsync(file.StoredName, cancellationToken);
            }
            catch (DirectoryNotFoundException)
            {
                // Already gone.
            }

            var fileId = file.Id;
            foreach (var job in await db.AiJobs.Where(j => j.InputFileId == fileId).ToListAsync(cancellationToken))
            {
                job.ReleaseInputFile();
            }

            db.StoredFiles.Remove(file);
        }

        await db.SaveChangesAsync(cancellationToken);
        return files.Count;
    }
}
