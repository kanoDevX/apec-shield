using ApecShield.Api.Logging;
using ApecShield.Application.Common.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace ApecShield.UnitTests.Logging;

public sealed class SensitiveDataDestructuringPolicyTests
{
    [Fact]
    public void SensitiveProperties_AreMasked()
    {
        var sink = new CollectingSink();
        using var logger = new LoggerConfiguration()
            .Destructure.With<SensitiveDataDestructuringPolicy>()
            .WriteTo.Sink(sink)
            .CreateLogger();

        logger.Information("Login {@Request}", new LoginProbe("student01", "Sup3r-Secret!"));

        var rendered = sink.Events.Single().Properties["Request"].ToString(format: null, System.Globalization.CultureInfo.InvariantCulture);
        rendered.ShouldContain("student01");
        rendered.ShouldContain("***");
        rendered.ShouldNotContain("Sup3r-Secret!");
    }

    private sealed record LoginProbe(string UserName, [property: Sensitive] string Password);

    private sealed class CollectingSink : ILogEventSink
    {
        public List<LogEvent> Events { get; } = [];

        public void Emit(LogEvent logEvent) => Events.Add(logEvent);
    }
}
