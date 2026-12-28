using System.Diagnostics;
using System.Text.Json;

namespace NetoRemote.Server.Services;

public sealed record TailscaleStatusInfo(bool Installed, bool Connected, string? DnsName, string? SelfUserLogin);

public static class TailscaleHelper
{
    public static TailscaleStatusInfo QueryStatus()
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "tailscale",
                Arguments = "status --json",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var proc = Process.Start(psi);
            if (proc is null)
                return new TailscaleStatusInfo(false, false, null, null);

            var output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit(3000);

            if (string.IsNullOrWhiteSpace(output))
                return new TailscaleStatusInfo(true, false, null, null);

            using var doc = JsonDocument.Parse(output);
            var root = doc.RootElement;
            var backendState = root.TryGetProperty("BackendState", out var bs) ? bs.GetString() : null;
            var connected = string.Equals(backendState, "Running", StringComparison.OrdinalIgnoreCase);

            string? dnsName = null;
            if (root.TryGetProperty("Self", out var self) &&
                self.TryGetProperty("DNSName", out var dnsEl) &&
                dnsEl.ValueKind == JsonValueKind.String)
            {
                dnsName = dnsEl.GetString()?.TrimEnd('.');
            }

            string? loginName = null;
            if (root.TryGetProperty("Self", out var self2) &&
                self2.TryGetProperty("UserID", out var uidEl) &&
                root.TryGetProperty("User", out var users) &&
                users.TryGetProperty(uidEl.ToString(), out var userObj) &&
                userObj.TryGetProperty("LoginName", out var loginEl))
            {
                loginName = loginEl.GetString();
            }

            return new TailscaleStatusInfo(true, connected, dnsName, loginName);
        }
        catch
        {
            return new TailscaleStatusInfo(false, false, null, null);
        }
    }
}
