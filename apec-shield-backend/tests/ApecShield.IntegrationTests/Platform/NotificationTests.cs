using System.Net;
using System.Text.Json;
using ApecShield.Application.Common.Notifications;
using ApecShield.Domain.Notifications;
using ApecShield.Infrastructure.Notifications;
using ApecShield.IntegrationTests.Exam;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.IntegrationTests.Platform;

/// <summary>
/// Backend prompt 14, F16: transactional outbox with at-least-once delivery and idempotent consumers, the real-time
/// notification centre and per-user preferences. Own fixture: the clock moves for the back-off.
/// </summary>
public sealed class NotificationTests(ExamApiFixture fixture) : IClassFixture<ExamApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Event_IsPushedInRealTime_WithTheUnreadCounter()
    {
        var (student, client) = await fixture.NewStudentAsync();
        await using var hub = fixture.NotificationHub(client);
        var received = new TaskCompletionSource<(JsonElement Notification, int Unread)>(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.On<JsonElement, int>("Notification", (n, unread) => received.TrySetResult((n, unread)));
        await hub.StartAsync(Ct);

        var testId = Guid.NewGuid();
        await RaiseAsync(NotificationTypes.TestOpened, student.Id, ("testId", testId));
        (await fixture.DispatchOutboxAsync()).ShouldBeGreaterThan(0);

        var (notification, unread) = await received.Task.WaitAsync(TimeSpan.FromSeconds(15), Ct);
        notification.GetProperty("type").GetString().ShouldBe(NotificationTypes.TestOpened);
        notification.GetProperty("payload").GetProperty("testId").GetString().ShouldBe(testId.ToString());
        unread.ShouldBe(1);
    }

    [Fact]
    public async Task OutboxSurvivesACrash_AndARepeatedDispatchDoesNotDuplicate()
    {
        var (student, client) = await fixture.NewStudentAsync();
        // "Crash": the event is committed but the dispatcher never ran; it is still pending after a restart.
        var id = await RaiseAsync(NotificationTypes.AccessRestored, student.Id, ("attemptId", Guid.NewGuid()));
        await using (var db = fixture.Database.AsSystem())
        {
            (await db.OutboxMessages.SingleAsync(m => m.Id == id, Ct)).IsPending.ShouldBeTrue();
        }

        await fixture.DispatchOutboxAsync();
        // At-least-once: the same message is delivered again (e.g. the process died before marking it processed).
        await using (var db = fixture.Database.AsSystem())
        {
            await db.OutboxMessages.Where(m => m.Id == id).ExecuteUpdateAsync(m => m.SetProperty(x => x.ProcessedAt, (DateTimeOffset?)null), Ct);
        }

        await fixture.DispatchOutboxAsync();

        (await ExamApiFixture.NotificationTypesAsync(client)).Count(t => string.Equals(t, NotificationTypes.AccessRestored, StringComparison.Ordinal)).ShouldBe(1);
        await using var check = fixture.Database.AsSystem();
        (await check.Notifications.CountAsync(n => n.SourceMessageId == id, Ct)).ShouldBe(1);
        (await check.OutboxMessages.SingleAsync(m => m.Id == id, Ct)).ProcessedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task FailingMessage_IsRetriedWithBackoff_AndDeadLetteredAfterTenFailures()
    {
        Guid id;
        await using (var db = fixture.Database.AsSystem())
        {
            var broken = OutboxMessage.Create(NotificationTypes.TestOpened, "not json", fixture.Time.GetUtcNow());
            db.OutboxMessages.Add(broken);
            await db.SaveChangesAsync(Ct);
            id = broken.Id;
        }

        await fixture.DispatchOutboxAsync();
        await fixture.DispatchOutboxAsync(); // not due yet: back-off
        await using (var db = fixture.Database.AsSystem())
        {
            var after = await db.OutboxMessages.SingleAsync(m => m.Id == id, Ct);
            after.Attempts.ShouldBe(1);
            after.NextAttemptAt.ShouldBeGreaterThan(fixture.Time.GetUtcNow());
            after.LastError.ShouldNotBeNullOrWhiteSpace();
        }

        for (var i = 1; i < OutboxMessage.MaxAttempts; i++)
        {
            fixture.Time.Advance(TimeSpan.FromHours(1.1));
            await fixture.DispatchOutboxAsync();
        }

        await using var check = fixture.Database.AsSystem();
        var dead = await check.OutboxMessages.SingleAsync(m => m.Id == id, Ct);
        dead.Attempts.ShouldBe(OutboxMessage.MaxAttempts);
        dead.DeadLetteredAt.ShouldNotBeNull();
        dead.IsPending.ShouldBeFalse();
    }

    [Fact]
    public async Task Preferences_SilenceAChannel_AndMarkReadWorks()
    {
        var (student, client) = await fixture.NewStudentAsync();
        using (var defaults = await client.GetAsync("/api/v1/me/notification-preferences"))
        {
            defaults.StatusCode.ShouldBe(HttpStatusCode.OK);
            var rows = (await ApiClient.JsonAsync(defaults)).EnumerateArray().ToList();
            rows.Count.ShouldBe(NotificationTypes.All.Count);
            rows.Single(r => string.Equals(r.GetProperty("eventType").GetString(), NotificationTypes.GradesPublished, StringComparison.Ordinal)).GetProperty("email").GetBoolean()
                .ShouldBeFalse("e-mail is opt-in");
        }

        using (var put = await client.PutAsync("/api/v1/me/notification-preferences", new
               {
                   preferences = new[] { new { eventType = NotificationTypes.TestOpened, inApp = false, email = false } },
               }))
        {
            put.StatusCode.ShouldBe(HttpStatusCode.OK, await put.Content.ReadAsStringAsync(Ct));
        }

        using (var bad = await client.PutAsync("/api/v1/me/notification-preferences", new
               {
                   preferences = new[] { new { eventType = "NoSuchEvent", inApp = true, email = false } },
               }))
        {
            bad.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        await RaiseAsync(NotificationTypes.TestOpened, student.Id, ("testId", Guid.NewGuid()));
        await RaiseAsync(NotificationTypes.AppealResolved, student.Id, ("appealId", Guid.NewGuid()));
        await RaiseAsync(NotificationTypes.AccessRestored, student.Id, ("attemptId", Guid.NewGuid()));
        await fixture.DispatchOutboxAsync();

        var types = await ExamApiFixture.NotificationTypesAsync(client);
        types.ShouldNotContain(NotificationTypes.TestOpened);
        types.Count.ShouldBe(2);

        using var page = await client.GetAsync("/api/v1/me/notifications");
        var json = await ApiClient.JsonAsync(page);
        json.GetProperty("unread").GetInt32().ShouldBe(2);
        var first = json.GetProperty("items")[0].GetProperty("id").GetGuid();
        using (var read = await client.PostAsync($"/api/v1/me/notifications/{first}/read"))
        {
            read.StatusCode.ShouldBeOneOf(HttpStatusCode.OK, HttpStatusCode.NoContent);
        }

        using (var all = await client.PostAsync("/api/v1/me/notifications/read-all"))
        {
            (await ApiClient.JsonAsync(all)).GetProperty("marked").GetInt32().ShouldBe(1);
        }

        using var after = await client.GetAsync("/api/v1/me/notifications?unreadOnly=true");
        (await ApiClient.JsonAsync(after)).GetProperty("unread").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task ViolationAlerts_AreOffByDefault()
    {
        var teacher = await fixture.TeacherAsync();
        var before = (await ExamApiFixture.NotificationTypesAsync(teacher)).Count(t => string.Equals(t, NotificationTypes.ViolationAlert, StringComparison.Ordinal));

        await RaiseAsync(NotificationTypes.ViolationAlert, fixture.Teacher.Id, ("attemptId", Guid.NewGuid()));
        await fixture.DispatchOutboxAsync();

        (await ExamApiFixture.NotificationTypesAsync(teacher)).Count(t => string.Equals(t, NotificationTypes.ViolationAlert, StringComparison.Ordinal)).ShouldBe(before);
    }

    /// <summary>Commits an event to the outbox the way a service does (inside its own unit of work).</summary>
    private async Task<Guid> RaiseAsync(string type, Guid userId, params (string Key, object Value)[] payload)
    {
        await using var db = fixture.Database.AsSystem();
        var message = OutboxMessage.Create(type,
            OutboxEnvelope.Serialize(new NotificationMessage(type, [userId], NotificationPayload.Of(payload))), fixture.Time.GetUtcNow());
        db.OutboxMessages.Add(message);
        await db.SaveChangesAsync(Ct);
        return message.Id;
    }
}
