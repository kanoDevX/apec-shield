using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Features.Exam;
using ApecShield.Domain.Academic;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Common;
using ApecShield.Domain.Modules;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Ai;
using ApecShield.Infrastructure.Ai.Background;
using ApecShield.Infrastructure.Identity;
using ApecShield.IntegrationTests.Ai;
using ApecShield.IntegrationTests.Auth;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace ApecShield.IntegrationTests.Exam;

/// <summary>
/// API host on a dedicated database with a controllable clock (<see cref="FakeTimeProvider"/>) and the
/// background sweeps switched off: tests advance time and run <see cref="IAttemptSweeper"/> themselves.
/// Tests are seeded directly through the domain model.
/// </summary>
public sealed class ExamApiFixture : AuthApiFixture
{
    private int _counter;
    private ApiClient? _admin;

    public FakeTimeProvider Time { get; } = new(DateTimeOffset.UtcNow);

    public AppUser Teacher { get; private set; } = null!;

    /// <summary>Full (MFA) session of <see cref="Teacher"/>, who owns every seeded test.</summary>
    public ApiClient TeacherClient { get; private set; } = null!;

    /// <summary>Full session of a second teacher who owns nothing seeded here.</summary>
    public ApiClient OtherTeacherClient { get; private set; } = null!;

    public IAttemptSweeper Sweeper => Factory.Services.GetRequiredService<IAttemptSweeper>();

    /// <summary>The AI service as seen by the API (in memory; verifies the request signatures).</summary>
    public StubAiService AiService { get; }

    /// <summary>Background AI work (planning, dispatch, polling, clean-up), driven by tests.</summary>
    internal AiJobRunner AiJobs => Factory.Services.GetRequiredService<AiJobRunner>();

    public ExamApiFixture()
    {
        AiService = new StubAiService(() => Factory.AiInboundSecret);
    }

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        (Teacher, TeacherClient) = await CreateTeacherSessionAsync("exam.teacher");
        (_, OtherTeacherClient) = await CreateTeacherSessionAsync("exam.other.teacher");
    }

    public override async ValueTask DisposeAsync()
    {
        TeacherClient.Dispose();
        _admin?.Dispose();
        OtherTeacherClient.Dispose();
        await base.DisposeAsync();
    }

    /// <summary>
    /// The owning teacher's client with a fresh access token (the fake clock moves past the token
    /// lifetime in long scenarios; a real client refreshes the same way).
    /// </summary>
    public async Task<ApiClient> TeacherAsync() => await RefreshedAsync(TeacherClient);

    public async Task<ApiClient> OtherTeacherAsync() => await RefreshedAsync(OtherTeacherClient);

    /// <summary>The bootstrap admin of this host (setup runs once per database, so the session is shared).</summary>
    public async Task<ApiClient> AdminAsync()
    {
        _admin ??= await CreateAdminSessionAsync("exam.admin");
        return await RefreshedAsync(_admin);
    }

    public static async Task<ApiClient> RefreshedAsync(ApiClient client)
    {
        using var response = await client.PostAsync("/api/v1/auth/refresh");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return client;
    }

    public async Task SetFullNameAsync(Guid userId, string fullName)
    {
        await using var db = Database.AsSystem();
        var user = await db.Users.SingleAsync(u => u.Id == userId);
        user.FullName = fullName;
        await db.SaveChangesAsync();
    }

    protected override HostFactory CreateFactory(string connectionString) => new(
        connectionString,
        new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["Exam:BackgroundSweepsEnabled"] = "false",
            ["ForwardedHeaders:KnownProxies:0"] = TestClientIpStartupFilter.TrustedProxy,
        },
        services =>
        {
            services.AddSingleton<TimeProvider>(Time);
            services.AddSingleton<Microsoft.AspNetCore.Hosting.IStartupFilter, TestClientIpStartupFilter>();
            services.AddHttpClient(AiServiceClient.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => AiService);
        });

    /// <summary>A draft test (editable, no attempts) of <see cref="Teacher"/>.</summary>
    public async Task<Guid> SeedDraftTestAsync()
    {
        var now = Time.GetUtcNow();
        await using var db = Database.AsSystem();
        var module = Module.Create(Teacher.Id, "Drilling", $"DR-{Interlocked.Increment(ref _counter)}", null, AcademicDefaults.SemesterId);
        db.Modules.Add(module);
        var test = Test.Create(module.Id, new TestSettings("Draft " + _counter, ContentLanguage.Ru, 30, now, now.AddDays(7)));
        db.Tests.Add(test);
        await db.SaveChangesAsync();
        return test.Id;
    }

    /// <summary>Signs a callback body like the AI service does (independent implementation of spec §12.1).</summary>
    public SignedCallback SignCallback(object body, long? timestamp = null, string keyId = "ai-1", string? secret = null)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(body);
        var unix = timestamp ?? Time.GetUtcNow().ToUnixTimeSeconds();
        var nonce = Guid.NewGuid().ToString();
        var canonical = string.Join('.', unix.ToString(CultureInfo.InvariantCulture), nonce, "POST", "/api/v1/internal/ai/callbacks",
            Convert.ToHexStringLower(SHA256.HashData(bytes)));
        var signature = "v1=" + Convert.ToHexStringLower(
            HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret ?? Factory.AiCallbackSecret), Encoding.UTF8.GetBytes(canonical)));
        return new SignedCallback(bytes, keyId, unix, nonce, signature);
    }

    /// <summary>Posts a callback without cookies or CSRF token, as the AI service does.</summary>
    public async Task<HttpResponseMessage> SendCallbackAsync(SignedCallback callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        using var http = Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
            AllowAutoRedirect = false,
        });
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/internal/ai/callbacks")
        {
            Content = new ByteArrayContent(callback.Body) { Headers = { ContentType = new("application/json") } },
        };
        request.Headers.Add("X-AS-KeyId", callback.KeyId);
        request.Headers.Add("X-AS-Timestamp", callback.Timestamp.ToString(CultureInfo.InvariantCulture));
        request.Headers.Add("X-AS-Nonce", callback.Nonce);
        request.Headers.Add("X-AS-Signature", callback.Signature);
        return await http.SendAsync(request);
    }

    public async Task<(AppUser User, ApiClient Client)> NewStudentAsync()
    {
        var name = $"exam.student{Interlocked.Increment(ref _counter)}";
        var user = await CreateUserAsync(name, Roles.Student);
        return (user, await LoginAsync(name));
    }

    /// <summary>Creates a published test in a new module with the given students assigned.</summary>
    public async Task<Guid> SeedTestAsync(IEnumerable<Guid> students, IReadOnlyList<QuestionContent>? questions = null,
        Func<TestSettings, TestSettings>? configure = null, string? accessCodeHash = null)
    {
        var now = Time.GetUtcNow();
        await using var db = Database.AsSystem();
        var module = Module.Create(Teacher.Id, "Reservoir engineering", $"EX-{Interlocked.Increment(ref _counter)}", null, AcademicDefaults.SemesterId);
        db.Modules.Add(module); // ids are generated when an entity is added
        foreach (var student in students)
        {
            module.AssignStudent(student, Teacher.Id, now);
        }

        var settings = new TestSettings("Exam " + _counter, ContentLanguage.En, 30, now.AddHours(-1), now.AddDays(1),
            ShuffleQuestions: false);
        var test = Test.Create(module.Id, configure?.Invoke(settings) ?? settings);
        db.Tests.Add(test);
        foreach (var question in questions ?? [ExamQuestions.SingleChoice("Q1"), ExamQuestions.SingleChoice("Q2")])
        {
            test.AddQuestion(question);
        }

        test.SetAccessCodeHash(accessCodeHash);
        test.Publish(now);
        await db.SaveChangesAsync();
        return test.Id;
    }

    /// <summary>A named network (F08) created directly in the database.</summary>
    public async Task<Guid> SeedNetworkAsync(params string[] cidrs)
    {
        await using var db = Database.AsSystem();
        var network = Domain.Networks.NamedNetwork.Create($"Seeded network {Interlocked.Increment(ref _counter)}", cidrs);
        db.NamedNetworks.Add(network);
        await db.SaveChangesAsync();
        return network.Id;
    }

    public async Task<Attempt> AttemptAsync(Guid attemptId)
    {
        await using var db = Database.AsSystem();
        return await db.Attempts.AsNoTracking().Include(a => a.Questions).SingleAsync(a => a.Id == attemptId);
    }

    public async Task<IReadOnlyList<ViolationEvent>> ViolationsAsync(Guid attemptId)
    {
        await using var db = Database.AsSystem();
        return await db.ViolationEvents.AsNoTracking().Where(v => v.AttemptId == attemptId).OrderBy(v => v.ServerTimestamp).ToListAsync();
    }

    public async Task<IReadOnlyList<QuestionVisit>> VisitsAsync(Guid attemptId)
    {
        await using var db = Database.AsSystem();
        return await db.QuestionVisits.AsNoTracking().Where(v => v.AttemptId == attemptId).ToListAsync();
    }

    /// <summary>BE14: runs the outbox dispatcher once (its background loop is off in tests).</summary>
    public async Task<int> DispatchOutboxAsync() =>
        await Factory.Services.GetRequiredService<ApecShield.Infrastructure.Notifications.OutboxDispatcher>()
            .DispatchDueAsync(TestContext.Current.CancellationToken);

    /// <summary>BE14: the types of the caller's in-app notifications, newest first.</summary>
    public static async Task<IReadOnlyList<string>> NotificationTypesAsync(ApiClient client)
    {
        using var response = await client.GetAsync("/api/v1/me/notifications?pageSize=100");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return [.. (await ApiClient.JsonAsync(response)).GetProperty("items").EnumerateArray().Select(n => n.GetProperty("type").GetString()!)];
    }

    public static async Task<Guid> StartAsync(ApiClient student, Guid testId)
    {
        using var response = await student.PostAsync($"/api/v1/me/tests/{testId}/attempts", new { });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await ApiClient.JsonAsync(response)).GetProperty("attemptId").GetGuid();
    }

    public static async Task<JsonElement> QuestionAsync(ApiClient student, Guid attemptId, int position)
    {
        using var response = await student.GetAsync($"/api/v1/me/attempts/{attemptId}/questions/{position}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return await ApiClient.JsonAsync(response);
    }

    /// <summary>A hub connection (long polling through the in-memory server) carrying the student's cookies.</summary>
    public HubConnection Hub(ApiClient student, Guid attemptId, string tabId) =>
        HubAt(student, $"https://localhost/hubs/exam?attemptId={attemptId}&tabId={tabId}");

    /// <summary>The teacher's monitor hub connection.</summary>
    public HubConnection MonitorHub(ApiClient teacher) => HubAt(teacher, "https://localhost/hubs/monitor");

    /// <summary>BE14: the notification centre hub of any signed-in user.</summary>
    public HubConnection NotificationHub(ApiClient client) => HubAt(client, "https://localhost/hubs/notifications");

    private HubConnection HubAt(ApiClient client, string url)
    {
        ArgumentNullException.ThrowIfNull(client);
        var cookies = string.Join("; ", client.Cookies.Select(c => $"{c.Key}={c.Value}"));
        return new HubConnectionBuilder()
            .WithUrl(url, options =>
            {
                options.HttpMessageHandlerFactory = _ => Factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.Headers["Cookie"] = cookies;
            })
            .Build();
    }
}
