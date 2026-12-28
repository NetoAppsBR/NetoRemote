using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using NetoRemote.Core.Security;

namespace NetoRemote.Server.Services;

public sealed record LocalNetworkInfo(
    string? PrimaryIp,
    IReadOnlyList<string> AvailableIps,
    string MachineHostName);

/// <summary>
/// Detecta os endereços IPv4 privados ativos da rede local (Wi-Fi / cabo) do computador,
/// ignorando adaptadores virtuais, túneis e VPNs para gerar o QR Code automaticamente.
/// </summary>
public static class LocalNetworkHelper
{
    private static readonly string[] IgnoredAdapterKeywords =
    [
        "vethernet",
        "wsl",
        "hyper-v",
        "virtual",
        "vmware",
        "virtualbox",
        "vbox",
        "docker",
        "tailscale",
        "zerotier",
        "wireguard",
        "nordlynx",
        "tap-",
        "tun",
        "bluetooth",
        "hamachi",
        "radmin",
        "loopback"
    ];

    public static LocalNetworkInfo QueryLocalNetwork()
    {
        var candidates = new List<(string Ip, int Score)>();

        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up)
                    continue;

                if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                    continue;

                if (IsIgnoredAdapter(nic))
                    continue;

                IPInterfaceProperties props;
                try { props = nic.GetIPProperties(); }
                catch { continue; }

                var hasIpv4Gateway = props.GatewayAddresses.Any(g =>
                    g.Address.AddressFamily == AddressFamily.InterNetwork &&
                    !IPAddress.Any.Equals(g.Address));

                foreach (var uni in props.UnicastAddresses)
                {
                    var ip = uni.Address;
                    if (ip.AddressFamily != AddressFamily.InterNetwork)
                        continue;

                    if (IPAddress.IsLoopback(ip) || !OriginHostValidator.IsPrivateOrLoopbackIp(ip))
                        continue;

                    var score = 0;
                    if (hasIpv4Gateway) score += 100;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) score += 60;
                    else if (nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet) score += 55;

                    var bytes = ip.GetAddressBytes();
                    if (bytes[0] == 192 && bytes[1] == 168) score += 15;
                    else if (bytes[0] == 10) score += 10;
                    else score += 5;

                    candidates.Add((ip.ToString(), score));
                }
            }
        }
        catch
        {
            // Fallback seguro caso o SO falhe ao listar interfaces
        }

        var orderedIps = candidates
            .OrderByDescending(c => c.Score)
            .ThenBy(c => c.Ip, StringComparer.Ordinal)
            .Select(c => c.Ip)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return new LocalNetworkInfo(
            PrimaryIp: orderedIps.Length > 0 ? orderedIps[0] : null,
            AvailableIps: orderedIps,
            MachineHostName: Environment.MachineName);
    }

    public static IReadOnlyList<string> BuildAllowedHosts(LocalNetworkInfo net)
    {
        var hosts = new List<string>(net.AvailableIps.Count + 2);
        hosts.AddRange(net.AvailableIps);

        if (!string.IsNullOrWhiteSpace(net.MachineHostName))
        {
            hosts.Add(net.MachineHostName);
            hosts.Add($"{net.MachineHostName}.local");
        }

        return hosts;
    }

    private static bool IsIgnoredAdapter(NetworkInterface nic)
    {
        var name = nic.Name ?? "";
        var desc = nic.Description ?? "";
        foreach (var kw in IgnoredAdapterKeywords)
        {
            if (name.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                desc.Contains(kw, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }
}
