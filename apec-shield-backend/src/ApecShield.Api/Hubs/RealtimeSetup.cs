using System.Text.Json.Serialization;
using ApecShield.Application.Features.Exam;

namespace ApecShield.Api.Hubs;

/// <summary>SignalR registration: exam hub, connection registry and the notifier used by the exam engine.</summary>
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
        services.AddSingleton<Security.ExamCallerFactory>();
        return services;
    }

    public static IEndpointRouteBuilder MapApecHubs(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHub<ExamHub>(ExamHub.Path);
        return endpoints;
    }
}
