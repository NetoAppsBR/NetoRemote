using NetoRemote.Core.Audio;
using NetoRemote.Core.Power;

namespace NetoRemote.Core.Sinric;

public sealed record MediaDispatchResult(bool Ok, string Message);

/// <summary>
/// Conecta os comandos validados do Sinric Pro (Alexa+) aos serviços de mídia, volume e energia.
/// Mantém separação estrita: nenhum comando de mídia jamais pode desligar o PC.
/// Melhoria 1: PowerState On durante contagem regressiva de 30s cancela o desligamento por voz.
/// </summary>
public sealed class SinricCommandDispatcher
{
    private readonly IVolumeService _volume;
    private readonly PowerManager _power;
    private readonly Func<string, CancellationToken, Task<MediaDispatchResult>> _mediaHandler;
    private readonly Func<bool> _isAdSkipVisible;

    public SinricCommandDispatcher(
        IVolumeService volume,
        PowerManager power,
        Func<string, CancellationToken, Task<MediaDispatchResult>> mediaHandler,
        Func<bool>? isAdSkipVisible = null)
    {
        _volume = volume;
        _power = power;
        _mediaHandler = mediaHandler;
        _isAdSkipVisible = isAdSkipVisible ?? (() => false);
    }

    public async Task<SinricExecutionResponse> HandleAsync(SinricMappedCommand cmd, CancellationToken ct = default)
    {
        switch (cmd.Kind)
        {
            // ==================== ENERGIA (isolada de mídia) ====================
            case SinricActionKind.PowerOff:
            {
                var res = _power.ScheduleShutdown("Alexa+");
                return new SinricExecutionResponse(true, res.Message, new { state = "Off" });
            }
            case SinricActionKind.PowerOn:
            {
                // Melhoria 1: se houver desligamento/reinício pendente, "Alexa, ligar computador" cancela!
                if (_power.CurrentState.IsPending)
                {
                    var cancelled = _power.CancelPending("Alexa+");
                    return new SinricExecutionResponse(true, cancelled.Message, new { state = "On" });
                }
                return new SinricExecutionResponse(true, "OK", new { state = "On" });
            }

            // ==================== VOLUME ====================
            case SinricActionKind.VolumeSet:
            {
                var target = Math.Clamp(cmd.VolumeValue ?? 50, 0, 100);
                var state = _volume.SetVolume(target);
                return new SinricExecutionResponse(true, $"Volume ajustado para {state.LevelPercent}%", new { volume = state.LevelPercent });
            }
            case SinricActionKind.VolumeAdjust:
            {
                var delta = cmd.VolumeDelta ?? 0;
                var state = _volume.AdjustVolume(delta);
                return new SinricExecutionResponse(true, $"Volume ajustado para {state.LevelPercent}%", new { volume = state.LevelPercent });
            }
            case SinricActionKind.VolumeMute:
            {
                var muted = cmd.MuteValue ?? true;
                var state = _volume.SetMute(muted);
                return new SinricExecutionResponse(true, state.IsMuted ? "Som silenciado" : "Som ativado", new { mute = state.IsMuted });
            }

            // ==================== MÍDIA (jamais aciona energia) ====================
            case SinricActionKind.MediaPlay:
                return await ForwardMediaAsync("play", cmd, ct);
            case SinricActionKind.MediaPause:
            case SinricActionKind.MediaStop:
                return await ForwardMediaAsync("pause", cmd, ct);
            case SinricActionKind.MediaNext:
                return await ForwardMediaAsync("next", cmd, ct);
            case SinricActionKind.MediaPrevious:
                return await ForwardMediaAsync("previous", cmd, ct);
            case SinricActionKind.MediaRewind:
                return await ForwardMediaAsync("seek_back", cmd, ct);
            case SinricActionKind.MediaStartOver:
                return await ForwardMediaAsync("start_over", cmd, ct);
            case SinricActionKind.MediaFastForward:
            {
                var action = _isAdSkipVisible() ? "skip_ad" : "skip_intro";
                return await ForwardMediaAsync(action, cmd, ct);
            }

            default:
                return new SinricExecutionResponse(false, $"Comando não suportado: {cmd.RawAction}");
        }
    }

    private async Task<SinricExecutionResponse> ForwardMediaAsync(string mediaAction, SinricMappedCommand cmd, CancellationToken ct)
    {
        var result = await _mediaHandler(mediaAction, ct);
        return new SinricExecutionResponse(result.Ok, result.Message, new { control = cmd.RawControl ?? mediaAction });
    }
}
