using ApecShield.Domain.Files;
using ApecShield.Infrastructure.Bank;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Content;

/// <summary>
/// Which question images a teacher may view and reference: their own uploads, images of questions in their
/// own tests (e.g. copied from a shared bank), and images of bank versions they can read.
/// </summary>
internal sealed class ImageAccess(ApecShieldDbContext db, OwnedContent owned, IBankAccessPolicy bank)
{
    public async Task<bool> TeacherMayUseAsync(Guid fileId, Guid teacherId, CancellationToken cancellationToken)
    {
        if (await db.StoredFiles.AnyAsync(
                f => f.Id == fileId && f.OwnerId == teacherId && f.Purpose == FilePurpose.QuestionImage, cancellationToken))
        {
            return true;
        }

        var tests = owned.Tests();
        if (await db.Questions.AnyAsync(q => q.ImageFileId == fileId && tests.Any(t => t.Id == q.TestId), cancellationToken))
        {
            return true;
        }

        return await bank.ReadableVersions().AnyAsync(v => v.ImageFileId == fileId, cancellationToken);
    }
}
