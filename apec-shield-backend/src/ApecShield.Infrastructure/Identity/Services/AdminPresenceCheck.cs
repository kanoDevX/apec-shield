using ApecShield.Application.Features.Setup;
using ApecShield.Infrastructure.Persistence.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ApecShield.Infrastructure.Identity.Services;

/// <summary>Logs a warning at start-up while no Admin exists (the setup page is open).</summary>
internal sealed partial class AdminPresenceCheck(IServiceScopeFactory scopes, ILogger<AdminPresenceCheck> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<SystemSessionScope>().Activate();
            if (await scope.ServiceProvider.GetRequiredService<ISetupService>().IsSetupRequiredAsync(stoppingToken))
            {
                LogSetupRequired(logger);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogCheckFailed(logger, ex);
        }
    }

    [LoggerMessage(EventId = 3101, Level = LogLevel.Warning,
        Message = "No administrator exists yet. Complete the first-run setup at /setup with the bootstrap secret.")]
    private static partial void LogSetupRequired(ILogger logger);

    [LoggerMessage(EventId = 3102, Level = LogLevel.Warning, Message = "Could not check for an administrator account")]
    private static partial void LogCheckFailed(ILogger logger, Exception exception);
}
