using System.Net;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ApecShield.IntegrationTests.Security;

/// <summary>
/// Backend prompt 08 §6 / spec §10 #06 #10: every endpoint states its policy; only the reviewed list is anonymous.
/// Also pins the named rate-limit policies of prompt 08 §3 to their endpoints.
/// </summary>
public sealed class EndpointPolicyTests(ApecShieldApiFactory factory) : IClassFixture<ApecShieldApiFactory>
{
    /// <summary>The only anonymous endpoints, each with the reason it must be reachable without a session.</summary>
    private static readonly Dictionary<string, string> Anonymous = new(StringComparer.Ordinal)
    {
        ["GET /api/v1/auth/csrf"] = "issues the antiforgery token before login",
        ["POST /api/v1/auth/login"] = "password step (rate limited; uniform failures)",
        ["POST /api/v1/auth/mfa/verify"] = "second factor, bound to the protected pending-login ticket cookie",
        ["POST /api/v1/auth/refresh"] = "rotates the HttpOnly refresh cookie",
        ["POST /api/v1/auth/logout"] = "revokes whatever refresh cookie is present",
        ["GET /api/v1/setup/status"] = "first-run detection",
        ["POST /api/v1/setup/admin"] = "first-run bootstrap, needs the one-time secret (3/hour)",
        ["POST /api/v1/internal/ai/callbacks"] = "AI service callback, HMAC-signed (spec §10 #17)",
        ["* /health/live"] = "liveness probe",
        ["* /health/ready"] = "readiness probe, loopback only",
        ["* /api/{**path}"] = "unknown API routes answer 404 problems",
    };

    /// <summary>Endpoint → named rate-limit policy (prompt 08 §3).</summary>
    private static readonly Dictionary<string, string> RateLimited = new(StringComparer.Ordinal)
    {
        ["POST /api/v1/auth/login"] = "login",
        ["POST /api/v1/auth/mfa/verify"] = "mfa",
        ["POST /api/v1/auth/mfa/enable"] = "mfa",
        ["POST /api/v1/setup/admin"] = "setup",
        ["PUT /api/v1/me/attempts/{id:guid}/questions/{position:int}/answer"] = "exam-answer",
        ["POST /api/v1/me/attempts/{id:guid}/violations"] = "exam-violation",
        ["POST /api/v1/files/question-images"] = "upload",
        ["POST /api/v1/admin/students/import/"] = "upload",
        ["POST /api/v1/ai/import"] = "ai",
        ["POST /api/v1/ai/analysis/attempts/{id:guid}"] = "ai",
        ["POST /api/v1/ai/analysis/tests/{id:guid}"] = "ai",
        ["GET /api/v1/tests/{id:guid}/export"] = "export",
        ["GET /api/v1/admin/students/import/slips/{token:guid}"] = "export",
    };

    [Fact]
    public void EveryEndpoint_HasAnExplicitPolicy_OrIsOnTheReviewedAnonymousList()
    {
        var endpoints = Endpoints();
        var offenders = new List<string>();
        foreach (var (key, endpoint) in endpoints)
        {
            var anonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;
            var policies = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>()
                .Where(a => !string.IsNullOrEmpty(a.Policy) || !string.IsNullOrEmpty(a.Roles))
                .ToList();
            if (anonymous && !Anonymous.ContainsKey(key))
            {
                offenders.Add($"{key}: anonymous but not on the reviewed list");
            }
            else if (!anonymous && policies.Count == 0)
            {
                offenders.Add($"{key}: no explicit authorization policy");
            }
        }

        offenders.ShouldBeEmpty();
        Anonymous.Keys.Except(endpoints.Select(e => e.Key), StringComparer.Ordinal).ShouldBeEmpty("stale anonymous entries");
        factory.Services.GetRequiredService<IOptions<AuthorizationOptions>>().Value.FallbackPolicy.ShouldNotBeNull();
    }

    [Fact]
    public void NamedRateLimitPolicies_AreAttachedToTheirEndpoints()
    {
        var endpoints = Endpoints().ToDictionary(e => e.Key, e => e.Endpoint, StringComparer.Ordinal);

        foreach (var (key, policy) in RateLimited)
        {
            endpoints.ShouldContainKey(key);
            endpoints[key].Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName.ShouldBe(policy, key);
            endpoints[key].Metadata.GetMetadata<EnableRateLimitingAttribute>().ShouldNotBeNull(key);
        }
    }

    [Fact]
    public async Task Setup_IsLimitedPerHour_WithARateLimitedProblem()
    {
        using var limited = new SetupLimitFactory();
        using var client = limited.CreateClient();
        var ct = TestContext.Current.CancellationToken;

        for (var i = 0; i < 2; i++)
        {
            using var allowed = await client.PostAsync(new Uri("/api/v1/setup/admin", UriKind.Relative), EmptyJson(), ct);
            allowed.StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests);
        }

        using var rejected = await client.PostAsync(new Uri("/api/v1/setup/admin", UriKind.Relative), EmptyJson(), ct);
        rejected.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        int.Parse(rejected.Headers.GetValues("Retry-After").Single(), System.Globalization.CultureInfo.InvariantCulture)
            .ShouldBeInRange(1, 3600);
        (await ApiClient.JsonAsync(rejected)).GetProperty("code").GetString().ShouldBe("RATE_LIMITED");
    }

    private static StringContent EmptyJson() => new("{}", System.Text.Encoding.UTF8, "application/json");

    private List<(string Key, RouteEndpoint Endpoint)> Endpoints()
    {
        using var _ = factory.CreateClient(); // starts the host
        return factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(e => (Key(e), e))
            .ToList();
    }

    private static string Key(RouteEndpoint endpoint)
    {
        var methods = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods;
        return $"{(methods is { Count: > 0 } ? string.Join(',', methods) : "*")} {endpoint.RoutePattern.RawText}";
    }

    private sealed class SetupLimitFactory : ApecShieldApiFactory
    {
        protected override IDictionary<string, string?> TestSettings
        {
            get
            {
                var settings = base.TestSettings;
                settings["RateLimits:SetupPerHour"] = "2";
                return settings;
            }
        }
    }
}
