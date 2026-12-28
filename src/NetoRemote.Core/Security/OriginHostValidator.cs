using NetoRemote.Core.Config;

namespace NetoRemote.Core.Security;

public sealed record OriginHostCheckResult(bool Allowed, string? Reason);

/// <summary>
/// Valida Host, Origin e (opcionalmente) Tailscale-User-Login em todas as conexões
/// HTTP e WebSocket, impedindo ataques DNS rebinding, CSRF/CSWSH e acesso ao painel pela porta do celular.
/// </summary>
public static class OriginHostValidator
{
    public static OriginHostCheckResult ValidatePhoneRequest(
        string? hostHeader,
        string? originHeader,
        string? tailscaleUserLogin,
        bool isWebSocketOrMutating,
        AppConfig config)
    {
        if (string.IsNullOrWhiteSpace(hostHeader))
            return new OriginHostCheckResult(false, "Cabeçalho Host ausente");

        var hostOnly = StripPort(hostHeader.Trim());
        var allowedHosts = BuildAllowedPhoneHosts(config);
        if (!allowedHosts.Contains(hostOnly))
            return new OriginHostCheckResult(false, $"Host não autorizado: {hostOnly}");

        if (!string.IsNullOrWhiteSpace(originHeader))
        {
            if (!Uri.TryCreate(originHeader.Trim(), UriKind.Absolute, out var originUri))
                return new OriginHostCheckResult(false, "Origin malformado");

            var originHost = originUri.Host.ToLowerInvariant();
            if (!allowedHosts.Contains(originHost))
                return new OriginHostCheckResult(false, $"Origin não autorizado: {originHost}");

            // Exige correspondência direta entre Origin e Host (impede página local em outra porta acessar a porta do celular)
            if (!string.Equals(originHost, hostOnly, StringComparison.OrdinalIgnoreCase))
                return new OriginHostCheckResult(false, $"Origin ({originHost}) não corresponde ao Host ({hostOnly})");

            if (IsLoopbackHost(originHost) && originUri.Port != config.PhonePort)
                return new OriginHostCheckResult(false, $"Porta do Origin loopback não autorizada: {originUri.Port}");

            // Para hosts Tailscale (*.ts.net), exigir HTTPS
            if (originHost.EndsWith(".ts.net", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(originUri.Scheme, "https", StringComparison.OrdinalIgnoreCase))
            {
                return new OriginHostCheckResult(false, "Origin Tailscale deve usar HTTPS");
            }
        }
        else if (isWebSocketOrMutating)
        {
            return new OriginHostCheckResult(false, "Cabeçalho Origin obrigatório para WebSocket e ações");
        }

        // Camada extra opcional (Melhoria 4): se o usuário configurar seu login Tailscale,
        // qualquer pedido vindo via Tailscale (com cabeçalho presente ou host .ts.net) deve bater.
        if (!string.IsNullOrWhiteSpace(config.AllowedTailscaleUserLogin))
        {
            var isTailscaleHost = hostOnly.EndsWith(".ts.net", StringComparison.OrdinalIgnoreCase);
            if (isTailscaleHost || !string.IsNullOrWhiteSpace(tailscaleUserLogin))
            {
                if (!string.Equals(tailscaleUserLogin?.Trim(), config.AllowedTailscaleUserLogin.Trim(), StringComparison.OrdinalIgnoreCase))
                    return new OriginHostCheckResult(false, "Conta Tailscale não autorizada");
            }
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

    private static HashSet<string> BuildAllowedPhoneHosts(AppConfig config)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "127.0.0.1",
            "localhost",
            "[::1]",
            "::1"
        };

        if (!string.IsNullOrWhiteSpace(config.TailscaleHost))
        {
            set.Add(StripPort(config.TailscaleHost.Trim()));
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
