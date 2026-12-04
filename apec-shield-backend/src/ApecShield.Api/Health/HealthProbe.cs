using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ApecShield.Api.Health;

/// <summary>
/// <c>dotnet ApecShield.Api.dll --health-check</c>: the container HEALTHCHECK. Chiseled images have no shell or curl,
/// so the API binary probes its own <c>/health/live</c> over loopback HTTP and exits 0 (healthy) or 1. It runs before
/// the host is built, so no configuration or secret is loaded. Sends the first <c>AllowedHosts</c> entry as Host
/// header (host filtering rejects anything else in production).
/// </summary>
public static class HealthProbe
{
    public const string Argument = "--health-check";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    private static readonly char[] PortSeparators = [';', ','];

    public static bool IsRequested(IReadOnlyList<string> args) => args.Contains(Argument, StringComparer.Ordinal);

    /// <summary>Probes the port and host taken from the container environment.</summary>
    public static Task<int> RunAsync()
    {
        var ports = Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS") ?? "8080";
        var port = int.Parse(ports.Split(PortSeparators)[0], NumberStyles.None, CultureInfo.InvariantCulture);
        var host = (Environment.GetEnvironmentVariable("AllowedHosts") ?? "localhost").Split(';')[0];
        return RunAsync(port, host is "" or "*" ? "localhost" : host);
    }

    public static async Task<int> RunAsync(int port, string host)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, port, timeout.Token);
            await using var stream = client.GetStream();
            var request = Encoding.ASCII.GetBytes($"GET /health/live HTTP/1.1\r\nHost: {host}\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(request, timeout.Token);
            var buffer = new byte[32];
            var read = await stream.ReadAtLeastAsync(buffer, 12, throwOnEndOfStream: false, timeout.Token);
            var statusLine = Encoding.ASCII.GetString(buffer, 0, read);
            return statusLine.StartsWith("HTTP/1.1 200", StringComparison.Ordinal) ? 0 : 1;
        }
        catch (Exception ex) when (ex is SocketException or IOException or OperationCanceledException)
        {
            return 1;
        }
    }
}
