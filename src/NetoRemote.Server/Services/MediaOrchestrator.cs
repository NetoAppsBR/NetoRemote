using System.Diagnostics;
using System.Net.Sockets;
using NetoRemote.Core.Config;
using NetoRemote.Core.Input;
using NetoRemote.Core.Media;
using NetoRemote.Core.Players;
using NetoRemote.Core.Security;
using NetoRemote.Server.Native;

namespace NetoRemote.Server.Services;

public sealed record NowPlayingInfo(string Title, string Source, bool AdSkipAvailable);

/// <summary>
/// Orquestra o Roteador Inteligente unindo Extensão do Navegador, VLC HTTP e SMTC WinRT.
/// Pede estado fresco antes de executar comandos, trata ambiguidade avisando no PC e iPhone,
/// e confirma foco da janela antes de enviar qualquer tecla indispensável (ex.: F para tela cheia).
/// </summary>
public sealed class MediaOrchestrator
{
    private static readonly string[] BrowserProcessNames = ["brave", "chrome", "msedge"];

    private readonly ConfigStore _configStore;
    private readonly ISecretProtector _protector;
    private readonly ExtensionHubService _extensionHub;
    private readonly VlcHttpClient _vlcClient;
    private readonly SmtcMediaService _smtc;
    private readonly IInputInjector _input;
    private readonly MediaRouter _router = new();
    private readonly ILogger<MediaOrchestrator> _logger;

    private NowPlayingInfo _lastSummary = new("", "", false);

    public MediaOrchestrator(
        ConfigStore configStore,
        ISecretProtector protector,
        ExtensionHubService extensionHub,
        VlcHttpClient vlcClient,
        SmtcMediaService smtc,
        IInputInjector input,
        ILogger<MediaOrchestrator> logger)
    {
        _configStore = configStore;
        _protector = protector;
        _extensionHub = extensionHub;
        _vlcClient = vlcClient;
        _smtc = smtc;
        _input = input;
        _logger = logger;
    }

    public Action<string, string>? OnNotifyAmbiguity { get; set; }

    public NowPlayingInfo GetCachedSummary() => _lastSummary;

    public bool IsAdSkipVisible() => _extensionHub.HasVisibleSkipAd();

    public async Task<NowPlayingInfo> RefreshSummaryAsync(CancellationToken ct = default)
    {
        var candidates = await CollectCandidatesAsync(requestFreshExtension: false, ct);
        _router.RecordPlayingTargets(candidates);
        var decision = _router.Decide(candidates, "play");

        _lastSummary = decision.Target is not null
            ? new NowPlayingInfo(decision.Target.DisplayName, decision.Target.SourceLabel, _extensionHub.HasVisibleSkipAd())
            : new NowPlayingInfo("", "", _extensionHub.HasVisibleSkipAd());

        return _lastSummary;
    }

    public async Task<(bool Ok, string Message)> ExecuteMediaActionAsync(string action, CancellationToken ct = default)
    {
        // Pede estado fresco na hora do comando (regra da Seção 7)
        var candidates = await CollectCandidatesAsync(requestFreshExtension: true, ct);
        var decision = _router.Decide(candidates, action);

        _logger.LogInformation("Roteador Mídia: Ação={Action}, Destino={Kind}, Alvo={Target}, Ambíguo={Ambiguous}, Motivo={Reason}",
            action, decision.ChosenKind, decision.Target?.DisplayName ?? "-", decision.IsAmbiguous, decision.Reason);

        if (decision.IsAmbiguous)
        {
            OnNotifyAmbiguity?.Invoke("NetoRemote — Escolha o player", decision.Reason);
            return (false, decision.Reason);
        }

        switch (decision.ChosenKind)
        {
            case MediaTargetKind.Extension when decision.Target?.ExtensionTabId is int tabId:
            {
                var extRes = await _extensionHub.SendCommandAsync(tabId, action, ct);
                if (extRes.NeedsServerFullscreenKey || extRes.NeedsServerKey)
                {
                    var requestedKey = (extRes.Key ?? "f").Trim().ToLowerInvariant();
                    var allowedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "f", "left", "right", "space" };
                    var key = allowedKeys.Contains(requestedKey) ? requestedKey : "f";

                    // REGRA CRÍTICA (Seção 5): Nunca enviar tecla para a janela errada!
                    // Aguarda um instante após a extensão trazer a janela para frente e CONFIRMA que o foco está no navegador.
                    var confirmed = await WaitForBrowserFocusAsync(ct);
                    if (!confirmed)
                    {
                        var warn = "Não consegui confirmar o foco no navegador. Tecla cancelada por segurança.";
                        _logger.LogWarning(warn);
                        return (false, warn);
                    }
                    _input.KeyPress(key);
                    return (true, $"{decision.Target.DisplayName}: tecla '{key.ToUpperInvariant()}' enviada com foco confirmado.");
                }
                return (extRes.Ok, extRes.Message);
            }

            case MediaTargetKind.Vlc:
            {
                var cfg = _configStore.Current;
                var pwd = _protector.Unprotect(cfg.Vlc.PasswordProtected) ?? "";
                return await _vlcClient.ExecuteActionAsync(cfg.Vlc.HttpPort, pwd, action, cfg.LocalSkipIntroSeconds, ct);
            }

            case MediaTargetKind.Smtc when !string.IsNullOrWhiteSpace(decision.Target?.SmtcAppId):
            {
                var smtcRes = await _smtc.ExecuteActionAsync(decision.Target.SmtcAppId, action);
                if (!smtcRes.Ok && (action.Equals("seek_forward", StringComparison.OrdinalIgnoreCase)
                                    || action.Equals("seek_back", StringComparison.OrdinalIgnoreCase)))
                {
                    if (_input.IsForegroundWindowElevated())
                        return (false, "Janela de administrador em foco; não foi possível enviar seta.");

                    var arrowKey = action.Equals("seek_forward", StringComparison.OrdinalIgnoreCase) ? "right" : "left";
                    _input.KeyPress(arrowKey);
                    return (true, $"Plano B: tecla de seta ({arrowKey}) enviada para a janela ativa.");
                }
                return smtcRes;
            }

            case MediaTargetKind.WindowsMediaKey when decision.CanFallbackToGenericKey:
            {
                var key = action.ToLowerInvariant() switch
                {
                    "play" or "pause" => "media_play_pause",
                    "stop" => "media_stop",
                    "seek_forward" => "right",
                    "seek_back" => "left",
                    _ => null
                };
                if (key is null)
                    return (false, decision.Reason);

                if ((key == "right" || key == "left") && _input.IsForegroundWindowElevated())
                    return (false, "Janela de administrador em foco; não foi possível enviar seta.");

                _input.KeyPress(key);
                var msg = (key == "right" || key == "left")
                    ? $"Plano B: tecla de seta ({key}) enviada para a janela ativa."
                    : "Nenhum player específico ativo; enviada tecla geral de mídia do Windows.";
                return (true, msg);
            }

            default:
                return (false, decision.Reason);
        }
    }

    public async Task<(bool Ok, string Message)> TestVlcConnectionAsync(CancellationToken ct = default)
    {
        var cfg = _configStore.Current;
        var pwd = _protector.Unprotect(cfg.Vlc.PasswordProtected) ?? "";
        if (string.IsNullOrWhiteSpace(pwd))
            return (false, "Defina a senha HTTP do VLC primeiro.");

        var status = await _vlcClient.GetStatusAsync(cfg.Vlc.HttpPort, pwd, ct);
        return status.IsReachable
            ? (true, $"VLC conectado! Estado: {status.State} ({status.Title})")
            : (false, $"Não consegui conectar ao VLC em 127.0.0.1:{cfg.Vlc.HttpPort}. Verifique se o VLC está aberto com a interface Web ativada.");
    }

    private async Task<List<MediaTargetCandidate>> CollectCandidatesAsync(bool requestFreshExtension, CancellationToken ct)
    {
        var fg = _input.GetForegroundWindowInfo();
        var fgProc = fg?.ProcessName ?? "";
        var browserIsForeground = BrowserProcessNames.Any(b => fgProc.Equals(b, StringComparison.OrdinalIgnoreCase));
        var vlcIsForeground = fgProc.Equals("vlc", StringComparison.OrdinalIgnoreCase);

        // Consulta extensão, VLC (só se aberto e porta acessível) e SMTC em paralelo para eliminar atrasos
        var extTask = (requestFreshExtension && _extensionHub.IsConnected)
            ? _extensionHub.RequestRefreshAsync(ct)
            : Task.CompletedTask;
        var vlcTask = FetchVlcCandidateAsync(vlcIsForeground, ct);
        var smtcTask = _smtc.GetCandidatesAsync(fgProc);

        await Task.WhenAll(extTask, vlcTask, smtcTask);

        var candidates = new List<MediaTargetCandidate>();

        // 1. Extensão do navegador
        foreach (var tab in _extensionHub.GetTabs())
        {
            candidates.Add(new MediaTargetCandidate(
                TargetId: $"ext:{tab.TabId}",
                Kind: MediaTargetKind.Extension,
                DisplayName: $"{FormatSiteName(tab.Site)}: {tab.Title}",
                SourceLabel: FormatSiteName(tab.Site),
                IsPlaying: tab.Playing,
                IsFocused: browserIsForeground && tab.IsFocused,
                IsBrowser: true,
                AdSkipAvailable: tab.AdSkipAvailable,
                ExtensionTabId: tab.TabId));
        }

        // 2. VLC local (HTTP 127.0.0.1)
        var vlcCandidate = await vlcTask;
        if (vlcCandidate is not null)
            candidates.Add(vlcCandidate);

        // 3. SMTC (Windows)
        candidates.AddRange(await smtcTask);

        return candidates;
    }

    private async Task<MediaTargetCandidate?> FetchVlcCandidateAsync(bool vlcIsForeground, CancellationToken ct)
    {
        var cfg = _configStore.Current;
        var vlcPwd = _protector.Unprotect(cfg.Vlc.PasswordProtected);
        if (!cfg.Vlc.Enabled || string.IsNullOrWhiteSpace(vlcPwd))
            return null;

        if (!IsVlcProcessRunning())
            return null;

        if (!await IsLocalPortOpenAsync(cfg.Vlc.HttpPort, 150, ct))
            return null;

        var vlc = await _vlcClient.GetStatusAsync(cfg.Vlc.HttpPort, vlcPwd, ct);
        if (!vlc.IsReachable)
            return null;

        return new MediaTargetCandidate(
            TargetId: "vlc:local",
            Kind: MediaTargetKind.Vlc,
            DisplayName: $"VLC: {vlc.Title}",
            SourceLabel: "VLC",
            IsPlaying: vlc.State.Equals("playing", StringComparison.OrdinalIgnoreCase),
            IsFocused: vlcIsForeground,
            IsBrowser: false,
            AdSkipAvailable: false);
    }

    private static bool IsVlcProcessRunning()
    {
        var procs = Process.GetProcessesByName("vlc");
        var running = procs.Length > 0;
        foreach (var p in procs) p.Dispose();
        return running;
    }

    private static async Task<bool> IsLocalPortOpenAsync(int port, int timeoutMs, CancellationToken ct)
    {
        try
        {
            using var tcp = new TcpClient();
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(timeoutMs);
            await tcp.ConnectAsync("127.0.0.1", port, timeoutCts.Token);
            return tcp.Connected;
        }
        catch
        {
            return false;
        }
    }

    private async Task<bool> WaitForBrowserFocusAsync(CancellationToken ct)
    {
        for (var i = 0; i < 8; i++)
        {
            var fg = _input.GetForegroundWindowInfo();
            if (fg is not null && BrowserProcessNames.Any(b => fg.ProcessName.Equals(b, StringComparison.OrdinalIgnoreCase)))
                return true;
            await Task.Delay(50, ct);
        }
        return false;
    }

    private static string FormatSiteName(string site) => site.ToLowerInvariant() switch
    {
        "youtube" => "YouTube",
        "netflix" => "Netflix",
        "primevideo" => "Prime Video",
        "disneyplus" => "Disney+",
        "max" => "Max",
        _ => site
    };
}
