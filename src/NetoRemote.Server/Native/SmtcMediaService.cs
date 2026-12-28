using NetoRemote.Core.Media;
using Windows.Media.Control;

namespace NetoRemote.Server.Native;

/// <summary>
/// Integração WinRT com SMTC (GlobalSystemMediaTransportControlsSessionManager) para detectar e controlar
/// reprodução geral no Windows (Spotify, apps UWP, navegadores, etc.).
/// </summary>
public sealed class SmtcMediaService
{
    private static readonly string[] BrowserAppHints = ["brave", "chrome", "msedge", "edge", "firefox", "opera"];

    public async Task<IReadOnlyList<MediaTargetCandidate>> GetCandidatesAsync(string? foregroundProcessName)
    {
        var result = new List<MediaTargetCandidate>();
        try
        {
            var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var sessions = manager.GetSessions();
            foreach (var session in sessions)
            {
                var appId = session.SourceAppUserModelId ?? "Windows";
                var pb = session.GetPlaybackInfo();
                var playing = pb?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

                var title = appId;
                try
                {
                    var props = await session.TryGetMediaPropertiesAsync();
                    if (!string.IsNullOrWhiteSpace(props?.Title))
                        title = string.IsNullOrWhiteSpace(props.Artist) ? props.Title : $"{props.Artist} — {props.Title}";
                }
                catch { }

                var isBrowser = BrowserAppHints.Any(h => appId.Contains(h, StringComparison.OrdinalIgnoreCase));
                var isFocused = !string.IsNullOrWhiteSpace(foregroundProcessName) &&
                                appId.Contains(foregroundProcessName, StringComparison.OrdinalIgnoreCase);

                result.Add(new MediaTargetCandidate(
                    TargetId: "smtc:" + appId,
                    Kind: MediaTargetKind.Smtc,
                    DisplayName: title,
                    SourceLabel: "Windows (SMTC)",
                    IsPlaying: playing,
                    IsFocused: isFocused,
                    IsBrowser: isBrowser,
                    AdSkipAvailable: false,
                    SmtcAppId: appId));
            }
        }
        catch
        {
            // SMTC pode não estar disponível em ambientes headless
        }

        return result;
    }

    public async Task<(bool Ok, string Message)> ExecuteActionAsync(string appId, string action)
    {
        try
        {
            var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var session = manager.GetSessions()
                .FirstOrDefault(s => string.Equals(s.SourceAppUserModelId, appId, StringComparison.OrdinalIgnoreCase));
            if (session is null)
                return (false, "Sessão de mídia do Windows não está mais ativa.");

            switch (action.ToLowerInvariant())
            {
                case "play":
                {
                    var ok = await session.TryPlayAsync();
                    return (ok, ok ? "Reproduzindo (SMTC)." : "App não aceitou comando Reproduzir.");
                }
                case "pause":
                case "stop":
                {
                    var ok = await session.TryPauseAsync();
                    return (ok, ok ? "Pausado (SMTC)." : "App não aceitou comando Pausar.");
                }
                case "next":
                {
                    var ok = await session.TrySkipNextAsync();
                    return (ok, ok ? "Próximo (SMTC)." : "App não suporta próximo item via SMTC.");
                }
                case "previous":
                {
                    var ok = await session.TrySkipPreviousAsync();
                    return (ok, ok ? "Anterior (SMTC)." : "App não suporta item anterior via SMTC.");
                }
                default:
                    return (false, $"Recurso '{action}' não disponível neste app via controle geral do Windows.");
            }
        }
        catch (Exception ex)
        {
            return (false, $"Erro ao controlar mídia via SMTC: {ex.Message}");
        }
    }
}
