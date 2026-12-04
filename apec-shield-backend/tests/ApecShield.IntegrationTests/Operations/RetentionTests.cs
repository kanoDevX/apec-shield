using System.Net;
using ApecShield.Infrastructure.Retention;
using ApecShield.IntegrationTests.Exam;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApecShield.IntegrationTests.Operations;

/// <summary>
/// Backend prompt 09 §4: exam evidence (violations, visits) is deleted after 3 years, refresh tokens 30 days after
/// expiry; recent data and the attempts themselves stay. Own fixture: the clock moves years ahead.
/// </summary>
public sealed class RetentionTests(ExamApiFixture fixture) : IClassFixture<ExamApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Purge_DeletesOnlyExpiredEvidenceAndTokens()
    {
        var oldAttempt = await AttemptWithEvidenceAsync();
        fixture.Time.Advance(TimeSpan.FromDays((3 * 365) + 2));
        var recentAttempt = await AttemptWithEvidenceAsync();

        var result = await fixture.Factory.Services.GetRequiredService<DataRetentionJob>().RunAsync(Ct);

        await using var db = fixture.Database.AsSystem();
        (await db.ViolationEvents.CountAsync(v => v.AttemptId == oldAttempt, Ct)).ShouldBe(0);
        (await db.QuestionVisits.CountAsync(v => v.AttemptId == oldAttempt, Ct)).ShouldBe(0);
        (await db.ViolationEvents.CountAsync(v => v.AttemptId == recentAttempt, Ct)).ShouldBeGreaterThan(0);
        (await db.QuestionVisits.CountAsync(v => v.AttemptId == recentAttempt, Ct)).ShouldBeGreaterThan(0);
        (await db.Attempts.CountAsync(a => a.Id == oldAttempt, Ct)).ShouldBe(1, "attempts and scores are kept");

        var tokenCutoff = fixture.Time.GetUtcNow().AddDays(-30);
        (await db.RefreshTokens.CountAsync(t => t.ExpiresAt < tokenCutoff, Ct)).ShouldBe(0);
        (await db.RefreshTokens.CountAsync(t => t.ExpiresAt > fixture.Time.GetUtcNow(), Ct)).ShouldBeGreaterThan(0,
            "current sessions survive");
        result.ViolationEvents.ShouldBeGreaterThan(0);
        result.QuestionVisits.ShouldBeGreaterThan(0);
        result.RefreshTokens.ShouldBeGreaterThan(0);

        (await fixture.Factory.Services.GetRequiredService<DataRetentionJob>().RunAsync(Ct)).Total.ShouldBe(0, "idempotent");
    }

    private async Task<Guid> AttemptWithEvidenceAsync()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id]);
        var attemptId = await ExamApiFixture.StartAsync(client, testId);
        await ExamApiFixture.QuestionAsync(client, attemptId, 1);
        fixture.Time.Advance(TimeSpan.FromSeconds(3));
        await ExamApiFixture.QuestionAsync(client, attemptId, 2);
        using var blur = await client.PostAsync($"/api/v1/me/attempts/{attemptId}/violations",
            new { type = "WindowBlur", durationMs = 800 });
        blur.StatusCode.ShouldBe(HttpStatusCode.OK);
        return attemptId;
    }
}
