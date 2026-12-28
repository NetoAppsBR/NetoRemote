namespace NetoRemote.Core.Input;

/// <summary>
/// Adapta o movimento de scroll conforme o aplicativo alvo sob o cursor:
/// - Navegadores e apps comuns: repassa o scroll fluido na velocidade normal.
/// - VLC: como cada evento de roda altera o volume em passos fixos (5%),
///   acumula o movimento com limiar mais alto e emite pulsos suaves de ±120
///   para evitar que o volume dispare rápido demais.
/// </summary>
public sealed class ScrollAdapter
{
    public const int WheelDelta = 120;
    public const int VlcStepThreshold = 260;
    public const long VlcMinIntervalMs = 80;
    public const long VlcResetIdleMs = 450;

    private readonly object _lock = new();
    private int _vlcAccumY;
    private int _vlcAccumX;
    private long _lastVlcEventMs;
    private long _lastVlcStepYMs;
    private long _lastVlcStepXMs;

    public static bool IsVlcProcess(string? processName) =>
        string.Equals(processName?.Trim(), "vlc", StringComparison.OrdinalIgnoreCase);

    public (int DeltaY, int DeltaX) Adapt(int rawDeltaY, int rawDeltaX, string? targetProcessName, long nowMs)
    {
        lock (_lock)
        {
            if (!IsVlcProcess(targetProcessName))
            {
                _vlcAccumY = 0;
                _vlcAccumX = 0;
                return (rawDeltaY, rawDeltaX);
            }

            if (nowMs - _lastVlcEventMs > VlcResetIdleMs)
            {
                _vlcAccumY = 0;
                _vlcAccumX = 0;
            }
            _lastVlcEventMs = nowMs;

            var outY = AdaptVlcAxis(rawDeltaY, ref _vlcAccumY, ref _lastVlcStepYMs, nowMs);
            var outX = AdaptVlcAxis(rawDeltaX, ref _vlcAccumX, ref _lastVlcStepXMs, nowMs);
            return (outY, outX);
        }
    }

    private static int AdaptVlcAxis(int rawDelta, ref int accum, ref long lastStepMs, long nowMs)
    {
        if (rawDelta == 0)
            return 0;

        // Ao inverter a direção do dedo, zera o resto anterior para resposta imediata
        if (accum != 0 && Math.Sign(rawDelta) != Math.Sign(accum))
            accum = 0;

        accum = Math.Clamp(accum + rawDelta, -VlcStepThreshold * 2, VlcStepThreshold * 2);

        if (Math.Abs(accum) < VlcStepThreshold)
            return 0;

        if (nowMs - lastStepMs < VlcMinIntervalMs)
            return 0;

        var sign = Math.Sign(accum);
        accum -= sign * VlcStepThreshold;
        lastStepMs = nowMs;
        return sign * WheelDelta;
    }
}
