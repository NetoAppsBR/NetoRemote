namespace NetoRemote.Core.Media;

public enum MediaTargetKind
{
    None,
    Extension,
    Vlc,
    Smtc,
    WindowsMediaKey
}

public sealed record MediaTargetCandidate(
    string TargetId,
    MediaTargetKind Kind,
    string DisplayName,
    string SourceLabel,
    bool IsPlaying,
    bool IsFocused,
    bool IsBrowser,
    bool AdSkipAvailable,
    int? ExtensionTabId = null,
    string? SmtcAppId = null,
    DateTimeOffset? LastPlayedUtc = null);

public sealed record MediaRouteDecision(
    MediaTargetKind ChosenKind,
    MediaTargetCandidate? Target,
    bool IsAmbiguous,
    string Reason,
    bool CanFallbackToGenericKey);

/// <summary>
/// Roteador Inteligente (Seção 7):
/// 1. Se um player conhecido está em foco na tela:
///    - Se ele está tocando, ou se a ação não é pause/stop (ex.: play, seek, próximo), controla o player em foco.
///    - Se ele está pausado e a ação é pause/stop, pausa quem estiver tocando agora.
/// 2. O que está tocando agora (extensão, VLC ou SMTC — fundindo navegador+SMTC em um alvo só com preferência à extensão).
/// 3. Se houver mais de um tocando sem foco claro -> AMBÍGUO (recusa e avisa).
/// 4. Se nada estiver tocando e nenhum player em foco: o último que tocou (até 4 horas).
/// 5. Único player disponível.
/// 6. Tecla geral do Windows (play/pause/stop + plano B de setas para seek_forward/seek_back).
/// </summary>
public sealed class MediaRouter
{
    private static readonly TimeSpan LastPlayedWindow = TimeSpan.FromHours(4);
    private static readonly HashSet<string> GenericKeySafeActions = new(StringComparer.OrdinalIgnoreCase)
    {
        "play", "pause", "stop", "seek_forward", "seek_back"
    };

    private readonly object _lock = new();
    private string? _lastPlayedTargetId;
    private DateTimeOffset _lastPlayedAtUtc = DateTimeOffset.MinValue;

    public void RecordPlayingTargets(IEnumerable<MediaTargetCandidate> candidates, DateTimeOffset? nowUtc = null)
    {
        var now = nowUtc ?? DateTimeOffset.UtcNow;
        var merged = DeduplicateBrowserTargets(candidates);
        var playing = merged.Where(c => c.IsPlaying).ToList();
        if (playing.Count == 0) return;

        var preferred = playing.FirstOrDefault(p => p.IsFocused) ?? playing[0];
        lock (_lock)
        {
            _lastPlayedTargetId = preferred.TargetId;
            _lastPlayedAtUtc = now;
        }
    }

    public MediaRouteDecision Decide(
        IEnumerable<MediaTargetCandidate> rawCandidates,
        string action,
        DateTimeOffset? nowUtc = null)
    {
        var now = nowUtc ?? DateTimeOffset.UtcNow;
        var candidates = DeduplicateBrowserTargets(rawCandidates);
        var isPauseOrStop = string.Equals(action, "pause", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(action, "stop", StringComparison.OrdinalIgnoreCase);

        // Para skip_ad, prioriza qualquer aba com anúncio visível
        if (string.Equals(action, "skip_ad", StringComparison.OrdinalIgnoreCase))
        {
            var adTab = candidates.FirstOrDefault(c => c.Kind == MediaTargetKind.Extension && c.AdSkipAvailable);
            if (adTab is not null)
            {
                return new MediaRouteDecision(adTab.Kind, adTab, false,
                    $"Botão de anúncio detectado em {adTab.DisplayName}", false);
            }
        }

        // Prioridade para player conhecido em foco (ex.: usuário clicou no VLC ou na aba do vídeo):
        // só cede para outro player tocando se o focado estiver pausado e o comando for pause/stop.
        var focusedCandidates = candidates.Where(c => c.IsFocused).ToList();
        var focused = focusedCandidates.FirstOrDefault(c => c.IsPlaying) ?? focusedCandidates.FirstOrDefault();
        if (focused is not null && (focused.IsPlaying || !isPauseOrStop))
        {
            if (focused.IsPlaying || string.Equals(action, "play", StringComparison.OrdinalIgnoreCase))
                RecordTarget(focused.TargetId, now);

            return new MediaRouteDecision(focused.Kind, focused, false,
                $"Player em foco: {focused.DisplayName}", false);
        }

        // Atualiza histórico se houver alguém tocando agora
        var playing = candidates.Where(c => c.IsPlaying).ToList();
        if (playing.Count == 1)
        {
            RecordTarget(playing[0].TargetId, now);
            return new MediaRouteDecision(playing[0].Kind, playing[0], false,
                $"Alvo tocando agora: {playing[0].DisplayName}", false);
        }

        if (playing.Count > 1)
        {
            var focusedPlaying = playing.Where(p => p.IsFocused).ToList();
            if (focusedPlaying.Count == 1)
            {
                RecordTarget(focusedPlaying[0].TargetId, now);
                return new MediaRouteDecision(focusedPlaying[0].Kind, focusedPlaying[0], false,
                    $"Múltiplos tocando; escolhido o em foco: {focusedPlaying[0].DisplayName}", false);
            }

            // Regra explícita da Seção 7: dois tocando e nenhum em foco -> não executar e avisar!
            var names = string.Join(" e ", playing.Select(p => p.DisplayName));
            return new MediaRouteDecision(MediaTargetKind.None, null, true,
                $"Há mais de uma mídia tocando sem foco claro ({names}). Pause uma delas ou clique na janela desejada.", false);
        }

        // Nenhum tocando e nenhum player em foco: último que tocou (até 4 horas)
        string? lastId;
        DateTimeOffset lastTime;
        lock (_lock)
        {
            lastId = _lastPlayedTargetId;
            lastTime = _lastPlayedAtUtc;
        }

        if (!string.IsNullOrEmpty(lastId) && now - lastTime <= LastPlayedWindow)
        {
            var lastMatch = candidates.FirstOrDefault(c => string.Equals(c.TargetId, lastId, StringComparison.Ordinal));
            if (lastMatch is not null)
            {
                return new MediaRouteDecision(lastMatch.Kind, lastMatch, false,
                    $"Último que tocou recentemente: {lastMatch.DisplayName}", false);
            }
        }

        // Também aceita LastPlayedUtc vindo no próprio candidato (se dentro de 4h)
        var recentCandidate = candidates
            .Where(c => c.LastPlayedUtc.HasValue && now - c.LastPlayedUtc.Value <= LastPlayedWindow)
            .OrderByDescending(c => c.LastPlayedUtc)
            .FirstOrDefault();
        if (recentCandidate is not null)
        {
            return new MediaRouteDecision(recentCandidate.Kind, recentCandidate, false,
                $"Último que tocou recentemente: {recentCandidate.DisplayName}", false);
        }

        // Janela em foco (caso tenha sido pause/stop sem ninguém tocando)
        if (focused is not null)
        {
            return new MediaRouteDecision(focused.Kind, focused, false,
                $"Janela em foco: {focused.DisplayName}", false);
        }

        // Se existir apenas 1 candidato conhecido (ex.: aba aberta pausada ou VLC aberto pausado), usa-o
        if (candidates.Count == 1)
        {
            return new MediaRouteDecision(candidates[0].Kind, candidates[0], false,
                $"Único player disponível: {candidates[0].DisplayName}", false);
        }

        // Plano B: Tecla geral do Windows (play/pause/stop + setas para avançar/voltar)
        if (GenericKeySafeActions.Contains(action))
        {
            return new MediaRouteDecision(MediaTargetKind.WindowsMediaKey, null, false,
                "Nenhum player específico detectado; usando comando geral do Windows.", true);
        }

        return new MediaRouteDecision(MediaTargetKind.None, null, false,
            $"Não encontrei nenhum player ou aba compatível para '{action}'.", false);
    }

    public static List<MediaTargetCandidate> DeduplicateBrowserTargets(IEnumerable<MediaTargetCandidate> rawCandidates)
    {
        var list = rawCandidates.ToList();
        var hasExtensionTarget = list.Any(c => c.Kind == MediaTargetKind.Extension);
        if (!hasExtensionTarget)
            return list;

        var extensionIsPlaying = list.Any(c => c.Kind == MediaTargetKind.Extension && c.IsPlaying);

        // O navegador aparece na extensão e no SMTC: prefere extensão, mas preserva SMTC de navegador
        // se ele estiver tocando ativamente (ex.: site não suportado como Twitch/Spotify Web) enquanto nenhuma aba suportada está tocando.
        return list.Where(c =>
        {
            if (c.Kind == MediaTargetKind.Smtc && c.IsBrowser)
                return !extensionIsPlaying && c.IsPlaying;
            return true;
        }).ToList();
    }

    private void RecordTarget(string targetId, DateTimeOffset now)
    {
        lock (_lock)
        {
            _lastPlayedTargetId = targetId;
            _lastPlayedAtUtc = now;
        }
    }
}
