using System.Net;
using ApecShield.Application.Features.Exam;
using ApecShield.IntegrationTests.Auth;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace ApecShield.IntegrationTests.Scenario;

/// <summary>
/// An empty platform (no admin, no users) with a controllable clock and the background sweeps off: the scenario
/// builds everything through the public API, exactly as the college would on the first day.
/// </summary>
public sealed class ExamScenarioFixture : AuthApiFixture
{
    public FakeTimeProvider Time { get; } = new(DateTimeOffset.UtcNow);

    public IAttemptSweeper Sweeper => Factory.Services.GetRequiredService<IAttemptSweeper>();

    protected override HostFactory CreateFactory(string connectionString) => new(
        connectionString,
        new Dictionary<string, string?>(StringComparer.Ordinal) { ["Exam:BackgroundSweepsEnabled"] = "false" },
        services => services.AddSingleton<TimeProvider>(Time));

    /// <summary>Enrolls TOTP with a code computed on the server's (fake) clock.</summary>
    public async Task EnrollTotpAsync(ApiClient client) => await EnrollMfaAsync(client, Time.GetUtcNow());

    /// <summary>Logs in with the temporary password from the admin and sets a personal one.</summary>
    public async Task<ApiClient> FirstLoginAsync(string userName, string temporaryPassword, string newPassword)
    {
        var client = await NewClientAsync();
        using (var login = await client.PostAsync("/api/v1/auth/login", new { userName, password = temporaryPassword }))
        {
            (await ApiClient.JsonAsync(login)).GetProperty("status").GetString().ShouldBe("PasswordChangeRequired");
        }

        using var change = await client.PostAsync("/api/v1/auth/change-password",
            new { currentPassword = temporaryPassword, newPassword });
        change.StatusCode.ShouldBe(HttpStatusCode.OK, await change.Content.ReadAsStringAsync());
        return client;
    }

    /// <summary>Exam hub connection (long polling through the in-memory server) with the client's cookies.</summary>
    public HubConnection Hub(ApiClient student, Guid attemptId, string tabId)
    {
        ArgumentNullException.ThrowIfNull(student);
        var cookies = string.Join("; ", student.Cookies.Select(c => $"{c.Key}={c.Value}"));
        return new HubConnectionBuilder()
            .WithUrl($"https://localhost/hubs/exam?attemptId={attemptId}&tabId={tabId}", options =>
            {
                options.HttpMessageHandlerFactory = _ => Factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.Headers["Cookie"] = cookies;
            })
            .Build();
    }
}
