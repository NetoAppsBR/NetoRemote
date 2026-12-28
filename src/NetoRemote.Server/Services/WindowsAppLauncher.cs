using System.Diagnostics;
using NetoRemote.Core.Config;
using NetoRemote.Core.Macros;
using NetoRemote.Server.Native;

namespace NetoRemote.Server.Services;

/// <summary>
/// Abre exclusivamente atalhos pré-cadastrados (URLs http/https ou executáveis .exe/.lnk).
/// Se o NetoRemote estiver no modo administrador opcional, usa explorer.exe para garantir
/// que os programas abertos continuem SEM elevação (Seção 11, Fase 6).
/// </summary>
public sealed class WindowsAppLauncher : IAppLauncher
{
    private readonly ILogger<WindowsAppLauncher> _logger;

    public WindowsAppLauncher(ILogger<WindowsAppLauncher> logger)
    {
        _logger = logger;
    }

    public (bool Ok, string Message) LaunchRegistered(string shortcutId, AppConfig config)
    {
        var item = config.Apps.FirstOrDefault(a => string.Equals(a.Id, shortcutId, StringComparison.Ordinal));
        if (item is null)
            return (false, "Atalho não cadastrado no painel.");

        var validation = AppLauncherPolicy.ValidateShortcutDefinition(item.Kind, item.Target);
        if (!validation.Valid || string.IsNullOrWhiteSpace(validation.NormalizedTarget))
            return (false, validation.Error ?? "Atalho inválido.");

        if (string.Equals(item.Kind, "app", StringComparison.OrdinalIgnoreCase) && !File.Exists(validation.NormalizedTarget))
            return (false, $"Arquivo do programa não encontrado: {item.Name}");

        try
        {
            LaunchUnelevated(validation.NormalizedTarget);
            _logger.LogInformation("Atalho aberto: {Name} ({Kind})", item.Name, item.Kind);
            return (true, $"Abrindo {item.Name}...");
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Falha ao abrir atalho {Name}: {Error}", item.Name, ex.Message);
            return (false, $"Não foi possível abrir {item.Name}.");
        }
    }

    public (bool Ok, string Message) OpenSafeBrowserUrl(string urlOrQuery)
    {
        var norm = AppLauncherPolicy.NormalizeBrowserNavigationTarget(urlOrQuery);
        if (!norm.Valid || string.IsNullOrWhiteSpace(norm.SafeUrl))
            return (false, norm.Error ?? "Endereço inválido.");

        try
        {
            LaunchUnelevated(norm.SafeUrl);
            return (true, "Endereço aberto no navegador.");
        }
        catch (Exception ex)
        {
            _logger.LogWarning("Falha ao abrir URL: {Error}", ex.Message);
            return (false, "Não foi possível abrir o endereço.");
        }
    }

    private static void LaunchUnelevated(string target)
    {
        if (Win32InputInjector.IsCurrentProcessElevated)
        {
            // Quando elevado, delega ao explorer.exe (que roda sem elevação na sessão do usuário)
            var psi = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
                UseShellExecute = false
            };
            psi.ArgumentList.Add(target);
            using var _ = Process.Start(psi);
            return;
        }

        using var proc = Process.Start(new ProcessStartInfo
        {
            FileName = target,
            UseShellExecute = true
        });
    }
}
