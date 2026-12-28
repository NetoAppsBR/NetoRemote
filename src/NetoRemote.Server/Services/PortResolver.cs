using System.Net;
using System.Net.Sockets;

namespace NetoRemote.Server.Services;

public static class PortResolver
{
    public static int FindAvailablePort(int preferredPort, int? avoidPort = null, bool bindAllInterfaces = false)
    {
        if (preferredPort != avoidPort && IsPortAvailable(preferredPort, bindAllInterfaces))
            return preferredPort;

        for (var p = preferredPort + 2; p < preferredPort + 100; p++)
        {
            if (p != avoidPort && IsPortAvailable(p, bindAllInterfaces))
                return p;
        }

        // Fallback: deixar o SO escolher
        var bindAddr = bindAllInterfaces ? IPAddress.Any : IPAddress.Loopback;
        using var listener = new TcpListener(bindAddr, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static bool IsPortAvailable(int port, bool bindAllInterfaces)
    {
        try
        {
            var bindAddr = bindAllInterfaces ? IPAddress.Any : IPAddress.Loopback;
            using var listener = new TcpListener(bindAddr, port);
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
