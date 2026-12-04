using System.Net;
using System.Net.Sockets;
using System.Text;
using ApecShield.Api.Health;

namespace ApecShield.IntegrationTests.Operations;

/// <summary>The container HEALTHCHECK probe (backend prompt 09 §2) against a minimal loopback HTTP server.</summary>
public sealed class HealthProbeTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("HTTP/1.1 200 OK", 0)]
    [InlineData("HTTP/1.1 503 Service Unavailable", 1)]
    [InlineData("HTTP/1.1 400 Bad Request", 1)]
    public async Task ExitCode_FollowsTheLivenessStatus(string statusLine, int expected)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var server = AnswerOnceAsync(listener, statusLine);

        var exitCode = await HealthProbe.RunAsync(port, "exam.apec.example");

        exitCode.ShouldBe(expected);
        (await server).ShouldStartWith("GET /health/live HTTP/1.1\r\nHost: exam.apec.example\r\n");
    }

    [Fact]
    public async Task NothingListening_IsUnhealthy()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        (await HealthProbe.RunAsync(port, "localhost")).ShouldBe(1);
    }

    [Fact]
    public void OnlyTheExplicitArgumentSelectsProbeMode()
    {
        HealthProbe.IsRequested(["--health-check"]).ShouldBeTrue();
        HealthProbe.IsRequested(["--urls", "http://+:8080"]).ShouldBeFalse();
    }

    private static async Task<string> AnswerOnceAsync(TcpListener listener, string statusLine)
    {
        using var client = await listener.AcceptTcpClientAsync(Ct);
        await using var stream = client.GetStream();
        var buffer = new byte[512];
        var read = await stream.ReadAsync(buffer, Ct);
        await stream.WriteAsync(Encoding.ASCII.GetBytes($"{statusLine}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"), Ct);
        return Encoding.ASCII.GetString(buffer, 0, read);
    }
}
