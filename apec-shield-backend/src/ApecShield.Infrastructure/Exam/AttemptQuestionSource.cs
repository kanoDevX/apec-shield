using ApecShield.Domain.Attempts;
using ApecShield.Domain.Questions;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Exam;

/// <summary>Loads the questions (with options and keys) that belong to an attempt.</summary>
internal sealed class AttemptQuestionSource(ApecShieldDbContext db)
{
    public async Task<Dictionary<Guid, Question>> LoadAsync(Attempt attempt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        var ids = attempt.Questions.Select(q => q.QuestionId).ToList();
        return await db.Questions.AsNoTracking()
            .Include(q => q.Options)
            .Where(q => ids.Contains(q.Id))
            .ToDictionaryAsync(q => q.Id, cancellationToken);
    }

    public Task<Question?> LoadOneAsync(Guid questionId, CancellationToken cancellationToken) =>
        db.Questions.AsNoTracking().Include(q => q.Options).SingleOrDefaultAsync(q => q.Id == questionId, cancellationToken);
}
