using System.Net;
using System.Net.Sockets;

namespace NetoRemote.Server.Services;

public static class PortResolver
{
    public static int FindAvailablePort(int preferredPort, int? avoidPort = null)
    {
        if (preferredPort != avoidPort && IsPortAvailable(preferredPort))
            return preferredPort;

        for (var p = preferredPort + 2; p < preferredPort + 100; p++)
        {
            if (p != avoidPort && IsPortAvailable(p))
                return p;
        }

        // Fallback: deixar o SO escolher
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static bool IsPortAvailable(int port)
    {
        try
        {
            using var listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            listener.Stop();
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }
}
