using ApecShield.Application.Features.Bank;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Bank;

/// <summary>
/// Usage statistics of a bank question over the caller's tests: which tests contain it, how often each version
/// was served, and the p-value (share of graded answers that were fully correct) per version and overall.
/// </summary>
internal sealed class BankUsageReader(ApecShieldDbContext db, OwnedContent owned)
{
    public async Task<BankUsageDto> ReadAsync(Guid bankQuestionId, CancellationToken cancellationToken)
    {
        var tests = owned.Tests();
        var usage = await (from q in db.Questions
                           join t in tests on q.TestId equals t.Id
                           where q.BankQuestionId == bankQuestionId
                           select new { t.Id, t.Title, q.BankVersionNo, InPool = q.DrawRuleId != null })
            .AsNoTracking().ToListAsync(cancellationToken);
        var testRows = usage.GroupBy(u => u.Id)
            .Select(g => new BankUsageTestDto(g.Key, g.First().Title, g.Max(u => u.BankVersionNo), g.Any(u => u.InPool)))
            .OrderBy(t => t.Title, StringComparer.CurrentCulture).ToList();

        var versions = db.BankQuestionVersions.Where(v => v.BankQuestionId == bankQuestionId);
        var served = await (from aq in db.AttemptQuestions
                            join a in db.Attempts on aq.AttemptId equals a.Id
                            join v in versions on aq.QuestionVersionId equals v.Id
                            where tests.Any(t => t.Id == a.TestId)
                            group aq by v.VersionNo into g
                            select new
                            {
                                VersionNo = g.Key,
                                Served = g.Count(),
                                Graded = g.Count(x => x.IsCorrect != null),
                                Correct = g.Count(x => x.IsCorrect == true),
                            })
            .ToListAsync(cancellationToken);

        var perVersion = served.OrderBy(s => s.VersionNo)
            .Select(s => new BankVersionUsageDto(s.VersionNo, s.Served, PValue(s.Correct, s.Graded))).ToList();
        return new BankUsageDto(testRows, served.Sum(s => s.Served), PValue(served.Sum(s => s.Correct), served.Sum(s => s.Graded)),
            perVersion);
    }

    private static decimal? PValue(int correct, int graded) => graded == 0 ? null : Math.Round((decimal)correct / graded, 3);
}
