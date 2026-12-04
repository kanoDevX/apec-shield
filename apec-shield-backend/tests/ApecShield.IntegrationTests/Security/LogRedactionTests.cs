using System.Net;
using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Features.Tests;
using ApecShield.IntegrationTests.Auth;
using ApecShield.IntegrationTests.Exam;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace ApecShield.IntegrationTests.Security;

/// <summary>
/// Backend prompt 08 §5 / spec §10 #19: runs the login, MFA, answer-save and AI-callback flows (including failures)
/// and asserts that the captured production-level logs contain none of the secrets that passed through them.
/// </summary>
public sealed class LogRedactionTests(ExamApiFixture fixture) : IClassFixture<ExamApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Logs_ContainNoPasswordsTokensCodesAnswersOrSignatures()
    {
        var secrets = new List<string> { AuthApiFixture.Password, fixture.Factory.AiCallbackSecret, fixture.Factory.AiInboundSecret };
        var before = fixture.Factory.Logs.Count;

        await LoginFlowsAsync(secrets);
        var attemptId = await AnswerFlowAsync(secrets);
        await CallbackFlowAsync(attemptId, secrets);

        var logs = fixture.Factory.Logs.Text();
        fixture.Factory.Logs.Count.ShouldBeGreaterThan(before + 10, "the flows were logged");
        logs.ShouldContain("/api/v1/auth/login");
        logs.ShouldContain("/api/v1/me/attempts/{id:guid}/questions/{position:int}/answer");
        foreach (var secret in secrets.Where(s => s.Length >= 6).Distinct(StringComparer.Ordinal))
        {
            logs.ShouldNotContain(secret, Case.Sensitive, $"a secret of {secret.Length} chars reached the logs");
        }
    }

    private async Task LoginFlowsAsync(List<string> secrets)
    {
        const string wrongPassword = "Wr0ng!Passw0rd-7f3a";
        secrets.Add(wrongPassword);
        await fixture.CreateUserAsync("log.teacher", Roles.Teacher);

        using (var anonymous = await fixture.NewClientAsync())
        using (var failed = await anonymous.PostAsync("/api/v1/auth/login", new { userName = "log.teacher", password = wrongPassword }))
        {
            failed.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        using var client = await fixture.LoginAsync("log.teacher");
        using var setup = await client.PostAsync("/api/v1/auth/mfa/setup");
        var sharedKey = (await ApiClient.JsonAsync(setup)).GetProperty("sharedKey").GetString()!;
        var code = AuthApiFixture.CurrentCode(sharedKey);
        secrets.AddRange([sharedKey, code]);
        using (var wrong = await client.PostAsync("/api/v1/auth/mfa/enable", new { code = string.Equals(code, "000000", StringComparison.Ordinal) ? "111111" : "000000" }))
        {
            wrong.IsSuccessStatusCode.ShouldBeFalse();
        }

        using var enable = await client.PostAsync("/api/v1/auth/mfa/enable", new { code });
        enable.StatusCode.ShouldBe(HttpStatusCode.OK);
        secrets.AddRange((await ApiClient.JsonAsync(enable)).GetProperty("recoveryCodes").EnumerateArray().Select(c => c.GetString()!));
        secrets.AddRange(client.Cookies.Values);
    }

    private async Task<Guid> AnswerFlowAsync(List<string> secrets)
    {
        const string essay = "Essay-secret-content: the reservoir pressure gradient drives the flow 4c1e";
        const string accessCode = "AC-9931-secret";
        secrets.AddRange([essay, accessCode]);
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id], [ExamQuestions.AllTypes()[^1]],
            accessCodeHash: AccessCodeHashOf(accessCode));

        using var start = await client.PostAsync($"/api/v1/me/tests/{testId}/attempts", new { accessCode });
        start.StatusCode.ShouldBe(HttpStatusCode.OK, await start.Content.ReadAsStringAsync(Ct));
        var attemptId = (await ApiClient.JsonAsync(start)).GetProperty("attemptId").GetGuid();
        await ExamApiFixture.QuestionAsync(client, attemptId, 1);
        using (var save = await client.PutAsync($"/api/v1/me/attempts/{attemptId}/questions/1/answer",
                   new { answer = new { type = "essay", text = essay }, clientSentAt = fixture.Time.GetUtcNow() }))
        {
            save.StatusCode.ShouldBe(HttpStatusCode.OK, await save.Content.ReadAsStringAsync(Ct));
        }

        secrets.AddRange(client.Cookies.Values);
        using var submit = await client.PostAsync($"/api/v1/me/attempts/{attemptId}/submit");
        submit.StatusCode.ShouldBe(HttpStatusCode.OK);
        return attemptId;
    }

    private async Task CallbackFlowAsync(Guid attemptId, List<string> secrets)
    {
        const string summary = "Summary-secret-text 81d2: answers match the cohort";
        secrets.Add(summary);
        using var accepted = await (await fixture.TeacherAsync()).PostAsync($"/api/v1/ai/analysis/attempts/{attemptId}");
        var jobId = (await ApiClient.JsonAsync(accepted)).GetProperty("jobId").GetGuid();
        (await fixture.AiJobs.DispatchAsync(jobId, Ct)).ShouldBeTrue();

        var body = new
        {
            jobId,
            type = "AttemptAnalysis",
            status = "Completed",
            result = new { riskScore = 5, riskLevel = "Low", signals = Array.Empty<object>(), summary },
        };
        var callback = fixture.SignCallback(body);
        secrets.Add(callback.Signature);
        using (var forged = await fixture.SendCallbackAsync(callback.WithSignature("v1=" + new string('a', 64))))
        {
            forged.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        using var valid = await fixture.SendCallbackAsync(callback);
        valid.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private string AccessCodeHashOf(string accessCode) =>
        fixture.Factory.Services.GetRequiredService<IAccessCodeHasher>().Hash(accessCode);
}
