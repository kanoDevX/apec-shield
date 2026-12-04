using System.Net;
using ApecShield.Domain.Attempts;
using ApecShield.IntegrationTests.Infrastructure;

namespace ApecShield.IntegrationTests.Exam;

/// <summary>BE12 F08: tests restricted to named networks; the client address honours only trusted proxies.</summary>
public sealed class NetworkRestrictionTests(ExamApiFixture fixture) : IClassFixture<ExamApiFixture>
{
    private const string Outside = "203.0.113.5";
    private const string Inside = "10.12.2.20";
    private static readonly string[] Universal = ["0.0.0.0/0"];
    private static readonly string[] HostBits = ["10.12.2.7/24"];
    private static readonly string[] Lab7 = ["10.7.0.0/16"];

    private static void From(ApiClient client, string peer, string? forwardedFor = null)
    {
        client.Headers[TestClientIpStartupFilter.Header] = peer;
        if (forwardedFor is null)
        {
            client.Headers.Remove("X-Forwarded-For");
        }
        else
        {
            client.Headers["X-Forwarded-For"] = forwardedFor;
        }
    }

    private async Task<(ApiClient Client, Guid TestId)> RestrictedTestAsync()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var network = await fixture.SeedNetworkAsync("10.12.2.0/24");
        var testId = await fixture.SeedTestAsync([student.Id], configure: s => s with { AllowedNetworkIds = [network] });
        return (client, testId);
    }

    [Fact]
    public async Task OutsideTheRange_CannotStart_AndEligibilitySaysWhy()
    {
        var (client, testId) = await RestrictedTestAsync();
        From(client, Outside);

        using (var eligibility = await client.GetAsync($"/api/v1/me/tests/{testId}/eligibility"))
        {
            eligibility.StatusCode.ShouldBe(HttpStatusCode.OK);
            var body = await ApiClient.JsonAsync(eligibility);
            body.GetProperty("eligible").GetBoolean().ShouldBeFalse();
            body.GetProperty("failures").EnumerateArray().Select(f => f.GetString()).ShouldBe(["NETWORK_NOT_ALLOWED"]);
        }

        using var start = await client.PostAsync($"/api/v1/me/tests/{testId}/attempts", new { });
        start.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ApiClient.JsonAsync(start)).GetProperty("code").GetString().ShouldBe("NETWORK_NOT_ALLOWED");
    }

    [Fact]
    public async Task SpoofedForwardedFor_FromAnUntrustedPeer_IsIgnored()
    {
        var (client, testId) = await RestrictedTestAsync();
        From(client, Outside, forwardedFor: Inside);

        using var start = await client.PostAsync($"/api/v1/me/tests/{testId}/attempts", new { });

        start.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ForwardedFor_FromTheTrustedProxy_IsHonoured()
    {
        var (client, testId) = await RestrictedTestAsync();
        From(client, TestClientIpStartupFilter.TrustedProxy, forwardedFor: Inside);

        using (var eligibility = await client.GetAsync($"/api/v1/me/tests/{testId}/eligibility"))
        {
            (await ApiClient.JsonAsync(eligibility)).GetProperty("eligible").GetBoolean().ShouldBeTrue();
        }

        await ExamApiFixture.StartAsync(client, testId);
    }

    [Fact]
    public async Task LeavingTheNetworkMidAttempt_TerminatesTheAttempt()
    {
        var (client, testId) = await RestrictedTestAsync();
        From(client, Inside);
        var attemptId = await ExamApiFixture.StartAsync(client, testId);
        await ExamApiFixture.QuestionAsync(client, attemptId, 1);

        From(client, Outside);
        using (var question = await client.GetAsync($"/api/v1/me/attempts/{attemptId}/questions/2"))
        {
            question.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await ApiClient.JsonAsync(question)).GetProperty("code").GetString().ShouldBe("NETWORK_NOT_ALLOWED");
        }

        var attempt = await fixture.AttemptAsync(attemptId);
        attempt.Status.ShouldBe(AttemptStatus.TerminatedViolation);
        (await fixture.ViolationsAsync(attemptId)).ShouldContain(v => v.Type == ViolationType.NetworkNotAllowed);
    }

    [Fact]
    public async Task UnrestrictedTests_IgnoreTheAddress()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id]);
        From(client, Outside);

        await ExamApiFixture.StartAsync(client, testId);
    }

    [Fact]
    public async Task Admin_ManagesNetworks_AndRefusesUnsafeRanges()
    {
        var admin = await fixture.AdminAsync();

        using (var wide = await admin.PostAsync("/api/v1/admin/networks", new { name = "Everyone", cidrs = Universal }))
        {
            wide.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await wide.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("NETWORK_CIDR_TOO_WIDE");
        }

        using (var hostBits = await admin.PostAsync("/api/v1/admin/networks", new { name = "Typo", cidrs = HostBits }))
        {
            hostBits.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        Guid id;
        using (var created = await admin.PostAsync("/api/v1/admin/networks", new { name = "Lab 7", cidrs = Lab7 }))
        {
            created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            id = (await ApiClient.JsonAsync(created)).GetProperty("id").GetGuid();
        }

        var (student, _) = await fixture.NewStudentAsync();
        await fixture.SeedTestAsync([student.Id], configure: s => s with { AllowedNetworkIds = [id] });
        using (var inUse = await admin.SendAsync(new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/admin/networks/{id}")))
        {
            inUse.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await ApiClient.JsonAsync(inUse)).GetProperty("code").GetString().ShouldBe("NETWORK_IN_USE");
        }

        var teacher = await fixture.TeacherAsync();
        using var list = await teacher.GetAsync("/api/v1/networks");
        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ApiClient.JsonAsync(list)).EnumerateArray().ShouldContain(n => n.GetProperty("id").GetGuid() == id);
    }
}
