using ApecShield.Domain.Notifications;
using ApecShield.Infrastructure.Retention;
using ApecShield.IntegrationTests.Exam;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApecShield.IntegrationTests.Operations;

/// <summary>
/// Backend prompt 14, F19 retention: notifications go after Retention.NotificationDays (180), processed outbox messages
/// after 7 days, and deactivated accounts are anonymised after Retention.DeactivatedAccountYears (5).
/// Own fixture: the clock moves years ahead.
/// </summary>
public sealed class ComplianceRetentionTests(ExamApiFixture fixture) : IClassFixture<ExamApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Retention_PurgesNotificationsAndOutbox_AndAnonymisesLongDeactivatedAccounts()
    {
        var (leaver, _) = await fixture.NewStudentAsync();
        var (stayer, _) = await fixture.NewStudentAsync();
        Guid oldNotification;
        Guid oldMessage;
        await using (var db = fixture.Database.AsSystem())
        {
            var notification = Notification.Create(stayer.Id, "TestOpened", "{}", Guid.NewGuid(), fixture.Time.GetUtcNow());
            var message = OutboxMessage.Create("TestOpened", "{}", fixture.Time.GetUtcNow());
            message.MarkProcessed(fixture.Time.GetUtcNow());
            db.Notifications.Add(notification);
            db.OutboxMessages.Add(message);
            var user = await db.Users.SingleAsync(u => u.Id == leaver.Id, Ct);
            user.IsActive = false;
            user.DeactivatedAt = fixture.Time.GetUtcNow();
            await db.SaveChangesAsync(Ct);
            (oldNotification, oldMessage) = (notification.Id, message.Id);
        }

        fixture.Time.Advance(TimeSpan.FromDays((5 * 365) + 3));
        Guid recentNotification;
        await using (var db = fixture.Database.AsSystem())
        {
            var recent = Notification.Create(stayer.Id, "TestOpened", "{}", Guid.NewGuid(), fixture.Time.GetUtcNow());
            db.Notifications.Add(recent);
            await db.SaveChangesAsync(Ct);
            recentNotification = recent.Id;
        }

        var result = await fixture.Factory.Services.GetRequiredService<DataRetentionJob>().RunAsync(Ct);

        await using var check = fixture.Database.AsSystem();
        (await check.Notifications.AnyAsync(n => n.Id == oldNotification, Ct)).ShouldBeFalse();
        (await check.Notifications.AnyAsync(n => n.Id == recentNotification, Ct)).ShouldBeTrue();
        (await check.OutboxMessages.AnyAsync(m => m.Id == oldMessage, Ct)).ShouldBeFalse();
        var anonymised = await check.Users.AsNoTracking().SingleAsync(u => u.Id == leaver.Id, Ct);
        anonymised.AnonymisedAt.ShouldNotBeNull();
        anonymised.Email.ShouldBeNull();
        (await check.Users.AsNoTracking().SingleAsync(u => u.Id == stayer.Id, Ct)).AnonymisedAt.ShouldBeNull("active accounts stay");
        result.Notifications.ShouldBeGreaterThan(0);
        result.OutboxMessages.ShouldBeGreaterThan(0);
        result.AnonymisedAccounts.ShouldBeGreaterThan(0);
    }
}
