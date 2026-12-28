using System.Net;
using System.Net.Sockets;
using NetoRemote.Core.Config;

namespace NetoRemote.Core.Security;

public sealed record OriginHostCheckResult(bool Allowed, string? Reason);

/// <summary>
/// Valida IP remoto (apenas rede local / loopback), Host e Origin em todas as conexões
/// HTTP e WebSocket, impedindo acesso público, DNS rebinding, CSRF/CSWSH e acesso ao painel pela porta do celular.
/// </summary>
public static class OriginHostValidator
{
    public static bool IsPrivateOrLoopbackIp(IPAddress? address)
    {
        if (address is null)
            return false;

        var normalized = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;

        if (IPAddress.IsLoopback(normalized))
            return true;

        if (normalized.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = normalized.GetAddressBytes();
            // 10.0.0.0/8
            if (b[0] == 10)
                return true;
            // 172.16.0.0/12
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                return true;
            // 192.168.0.0/16
            if (b[0] == 192 && b[1] == 168)
                return true;

            return false;
        }

        if (normalized.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (normalized.IsIPv6LinkLocal)
                return true;

            // Unique Local Address (fc00::/7)
            var b = normalized.GetAddressBytes();
            if ((b[0] & 0xFE) == 0xFC)
                return true;
        }

        return false;
    }

    public static OriginHostCheckResult ValidatePhoneRequest(
        string? hostHeader,
        string? originHeader,
        IPAddress? remoteIp,
        IEnumerable<string>? localAllowedHosts,
        bool isWebSocketOrMutating,
        AppConfig config)
    {
        if (remoteIp is not null && !IsPrivateOrLoopbackIp(remoteIp))
            return new OriginHostCheckResult(false, $"IP fora da rede local não autorizado: {remoteIp}");

        if (string.IsNullOrWhiteSpace(hostHeader))
            return new OriginHostCheckResult(false, "Cabeçalho Host ausente");

        var hostOnly = StripPort(hostHeader.Trim());
        var allowedHosts = BuildAllowedPhoneHosts(config, localAllowedHosts);
        if (!allowedHosts.Contains(hostOnly))
            return new OriginHostCheckResult(false, $"Host não autorizado: {hostOnly}");

        if (!string.IsNullOrWhiteSpace(originHeader))
        {
            if (!Uri.TryCreate(originHeader.Trim(), UriKind.Absolute, out var originUri))
                return new OriginHostCheckResult(false, "Origin malformado");

            if (!string.Equals(originUri.Scheme, "http", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(originUri.Scheme, "https", StringComparison.OrdinalIgnoreCase))
            {
                return new OriginHostCheckResult(false, $"Esquema de Origin não autorizado: {originUri.Scheme}");
            }

            var originHost = originUri.Host.ToLowerInvariant();
            if (!allowedHosts.Contains(originHost))
                return new OriginHostCheckResult(false, $"Origin não autorizado: {originHost}");

            // Exige correspondência direta entre Origin e Host (impede página em outro domínio ou porta acessar o celular)
            if (!string.Equals(originHost, hostOnly, StringComparison.OrdinalIgnoreCase))
                return new OriginHostCheckResult(false, $"Origin ({originHost}) não corresponde ao Host ({hostOnly})");

            if (originUri.Port != config.PhonePort)
                return new OriginHostCheckResult(false, $"Porta do Origin não autorizada: {originUri.Port}");
        }
        else if (isWebSocketOrMutating)
        {
            return new OriginHostCheckResult(false, "Cabeçalho Origin obrigatório para WebSocket e ações");
        }

        return new OriginHostCheckResult(true, null);
    }

    public static OriginHostCheckResult ValidateLocalPanelRequest(
        string? hostHeader,
        string? originHeader,
        int localPort,
        bool isMutating)
    {
        if (string.IsNullOrWhiteSpace(hostHeader))
            return new OriginHostCheckResult(false, "Cabeçalho Host ausente");

        var hostOnly = StripPort(hostHeader.Trim());
        if (!IsLoopbackHost(hostOnly))
            return new OriginHostCheckResult(false, $"Painel aceita apenas localhost (recebido: {hostOnly})");

        if (!string.IsNullOrWhiteSpace(originHeader))
        {
            if (!Uri.TryCreate(originHeader.Trim(), UriKind.Absolute, out var originUri))
                return new OriginHostCheckResult(false, "Origin malformado");

            if (!IsLoopbackHost(originUri.Host) || originUri.Port != localPort)
                return new OriginHostCheckResult(false, $"Origin inválido para o painel local: {originHeader}");
        }
        else if (isMutating)
        {
            return new OriginHostCheckResult(false, "Origin obrigatório para alterações no painel");
        }

        return new OriginHostCheckResult(true, null);
    }

    public static OriginHostCheckResult ValidateExtensionWebSocket(
        string? hostHeader,
        string? originHeader,
        string expectedExtensionId)
    {
        if (string.IsNullOrWhiteSpace(hostHeader) || !IsLoopbackHost(StripPort(hostHeader.Trim())))
            return new OriginHostCheckResult(false, "Extensão deve conectar apenas em 127.0.0.1");

        if (string.IsNullOrWhiteSpace(originHeader))
            return new OriginHostCheckResult(false, "Origin da extensão ausente");

        if (string.IsNullOrWhiteSpace(expectedExtensionId))
            return new OriginHostCheckResult(false, "ID fixo da extensão não configurado");

        var expectedOrigin = $"chrome-extension://{expectedExtensionId.Trim()}";
        if (!string.Equals(originHeader.Trim(), expectedOrigin, StringComparison.OrdinalIgnoreCase))
            return new OriginHostCheckResult(false, $"Origin da extensão não autorizado: {originHeader}");

        return new OriginHostCheckResult(true, null);
    }

    private static HashSet<string> BuildAllowedPhoneHosts(AppConfig config, IEnumerable<string>? localAllowedHosts)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "127.0.0.1",
            "localhost",
            "[::1]",
            "::1"
        };

        if (localAllowedHosts is not null)
        {
            foreach (var host in localAllowedHosts)
            {
                if (!string.IsNullOrWhiteSpace(host))
                    set.Add(StripPort(host.Trim()));
            }
        }

        if (!string.IsNullOrWhiteSpace(config.LocalHostOverride))
        {
            set.Add(StripPort(config.LocalHostOverride.Trim()));
        }

        return set;
    }

    private static bool IsLoopbackHost(string host) =>
        host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
        host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
        host.Equals("::1", StringComparison.OrdinalIgnoreCase) ||
        host.Equals("[::1]", StringComparison.OrdinalIgnoreCase);

    private static string StripPort(string hostHeader)
    {
        if (hostHeader.StartsWith('['))
        {
            var end = hostHeader.IndexOf(']');
            return end > 0 ? hostHeader[..(end + 1)] : hostHeader;
        }
        var colon = hostHeader.LastIndexOf(':');
        return colon > 0 ? hostHeader[..colon] : hostHeader;
    }

    /// <summary>
    /// Garante que o painel de configuração, APIs administrativas, diagnósticos e WebSocket da extensão
    /// jamais fiquem acessíveis pela porta do celular (47800).
    /// </summary>
    public static bool IsPathAllowedOnPhonePort(string? path)
    {
        var p = string.IsNullOrEmpty(path) ? "/" : path;
        if (p.StartsWith("/panel", StringComparison.OrdinalIgnoreCase) ||
            p.StartsWith("/api/admin", StringComparison.OrdinalIgnoreCase) ||
            p.StartsWith("/api/diag", StringComparison.OrdinalIgnoreCase) ||
            p.StartsWith("/api/extension", StringComparison.OrdinalIgnoreCase) ||
            p.StartsWith("/ws/extension", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        return true;
    }
}
