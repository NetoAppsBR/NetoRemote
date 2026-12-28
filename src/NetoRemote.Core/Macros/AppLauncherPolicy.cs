using NetoRemote.Core.Config;

namespace NetoRemote.Core.Macros;

public interface IAppLauncher
{
    (bool Ok, string Message) LaunchRegistered(string shortcutId, AppConfig config);
    (bool Ok, string Message) OpenSafeBrowserUrl(string urlOrQuery);
}

/// <summary>
/// Regras estritas de segurança para abertura de apps e sites a partir do celular:
/// - O celular só pode pedir abertura pelo ID de um atalho pré-cadastrado no painel local.
/// - URLs aceitam exclusivamente http:// ou https:// (nunca file://, javascript:, ms-msdt:, etc.).
/// - Apps locais aceitam apenas executáveis (.exe) ou atalhos (.lnk) existentes, sem shell arbitrário.
/// </summary>
public static class AppLauncherPolicy
{
    private static readonly HashSet<string> AllowedAppExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".lnk"
    };

    public static (bool Valid, string? NormalizedTarget, string? Error) ValidateShortcutDefinition(
        string kind,
        string target)
    {
        if (string.IsNullOrWhiteSpace(target))
            return (false, null, "Destino não pode estar vazio.");

        var trimmed = target.Trim();
        if (string.Equals(kind, "url", StringComparison.OrdinalIgnoreCase))
        {
            if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) ||
                (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
                 !string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)))
            {
                return (false, null, "Somente endereços http:// ou https:// são permitidos.");
            }
            return (true, uri.AbsoluteUri, null);
        }

        if (string.Equals(kind, "app", StringComparison.OrdinalIgnoreCase))
        {
            if (!Path.IsPathFullyQualified(trimmed) || trimmed.StartsWith(@"\\", StringComparison.Ordinal))
                return (false, null, "Informe um caminho absoluto local (não de rede).");

            var ext = Path.GetExtension(trimmed);
            if (!AllowedAppExtensions.Contains(ext))
                return (false, null, "Somente arquivos .exe ou .lnk são permitidos.");

            // Impede cadastrar interpretadores de shell genéricos como atalho
            var fileName = Path.GetFileName(trimmed).ToLowerInvariant();
            if (fileName is "cmd.exe" or "powershell.exe" or "pwsh.exe" or "wscript.exe" or "cscript.exe" or "mshta.exe" or "rundll32.exe" or "regsvr32.exe")
                return (false, null, "Interpretadores de comando não podem ser cadastrados como atalho.");

            return (true, trimmed, null);
        }

        return (false, null, "Tipo inválido. Use 'url' ou 'app'.");
    }

    public static (bool Valid, string? SafeUrl, string? Error) NormalizeBrowserNavigationTarget(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return (false, null, "Endereço vazio.");

        var trimmed = input.Trim();

        // Se começa com esquema explícito (ex.: javascript:, file:, data:, http:, https:), valida estritamente
        var colonIdx = trimmed.IndexOf(':');
        if (colonIdx > 0 && trimmed[..colonIdx].All(c => char.IsLetterOrDigit(c) || c is '+' or '-' or '.'))
        {
            if (Uri.TryCreate(trimmed, UriKind.Absolute, out var explicitUri))
            {
                if (!string.Equals(explicitUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(explicitUri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
                {
                    return (false, null, "Esquema de endereço não permitido. Use apenas http:// ou https://.");
                }
                return (true, explicitUri.AbsoluteUri, null);
            }
            return (false, null, "Endereço malformado.");
        }

        if (trimmed.Contains(' ') || !trimmed.Contains('.'))
        {
            // Termo de busca seguro no Google
            return (true, "https://www.google.com/search?q=" + Uri.EscapeDataString(trimmed), null);
        }

        var candidate = "https://" + trimmed;
        if (!Uri.TryCreate(candidate, UriKind.Absolute, out var uri) ||
            (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) &&
             !string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)))
        {
            return (false, null, "Esquema de endereço não permitido. Use apenas http:// ou https://.");
        }

        return (true, uri.AbsoluteUri, null);
    }
}
