using System.Text.Json.Serialization;
using ApecShield.Application.Features.Exam;
using ApecShield.Application.Features.Monitoring;
using ApecShield.Application.Features.Notifications;
using ApecShield.Application.Features.Sessions;

namespace ApecShield.Api.Hubs;

/// <summary>SignalR registration: exam and monitor hubs, connection registry and the notifiers used by the exam engine.</summary>
internal static class RealtimeSetup
{
    public static IServiceCollection AddApecRealtime(this IServiceCollection services)
    {
        services.AddSignalR(options =>
            {
                options.MaximumReceiveMessageSize = 16 * 1024;
                options.EnableDetailedErrors = false;
            })
            .AddJsonProtocol(options => options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        services.AddSingleton<InMemoryExamConnectionRegistry>();
        services.AddSingleton<IExamConnectionRegistry>(sp => sp.GetRequiredService<InMemoryExamConnectionRegistry>());
        services.AddSingleton<IHeartbeatTracker>(sp => sp.GetRequiredService<InMemoryExamConnectionRegistry>());
        services.AddSingleton<IExamNotifier, SignalRExamNotifier>();
        services.AddSingleton<IMonitorNotifier, SignalRMonitorNotifier>();
        services.AddSingleton<ILobbyNotifier, SignalRLobbyNotifier>();
        services.AddSingleton<INotificationRealtime, SignalRNotificationRealtime>();
        services.AddSingleton<Security.ExamCallerFactory>();
        return services;
    }

    public static IEndpointRouteBuilder MapApecHubs(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHub<ExamHub>(ExamHub.Path);
        endpoints.MapHub<MonitorHub>(MonitorHub.Path);
        endpoints.MapHub<LobbyHub>(LobbyHub.Path);
        endpoints.MapHub<NotificationHub>(NotificationHub.Path);
        return endpoints;
    }
}
