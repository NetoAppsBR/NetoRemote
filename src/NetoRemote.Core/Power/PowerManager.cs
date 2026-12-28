namespace NetoRemote.Core.Power;

/// <summary>
/// Gerencia ações de energia com segurança:
/// - Desligar e reiniciar usam contagem interna de 30 s dentro do próprio app (NUNCA shutdown /t 30).
/// - Cancelável a qualquer momento pelo iPhone, pela tela do PC ou pela Alexa (PowerState On).
/// - Ao chegar em 0 sem cancelamento, chama ShutdownNow()/RestartNow() (/t 0).
/// </summary>
public sealed class PowerManager : IDisposable
{
    private readonly IPowerExecutor _executor;
    private readonly int _countdownSeconds;
    private readonly TimeSpan _tickInterval;
    private readonly object _lock = new();

    private CancellationTokenSource? _pendingCts;
    private PowerCountdownState _state = new(PowerCountdownAction.None, 0, "");

    public PowerManager(
        IPowerExecutor executor,
        int countdownSeconds = 30,
        TimeSpan? tickInterval = null)
    {
        _executor = executor;
        _countdownSeconds = Math.Max(1, countdownSeconds);
        _tickInterval = tickInterval ?? TimeSpan.FromSeconds(1);
    }

    public event Action<PowerCountdownState>? StateChanged;
    public event Action<PowerCountdownAction, string>? ActionExecuted;

    public PowerCountdownState CurrentState
    {
        get { lock (_lock) return _state; }
    }

    public (bool Ok, string Message) LockNow()
    {
        _executor.LockWorkStation();
        return (true, "PC bloqueado.");
    }

    public (bool Ok, string Message) SuspendNow()
    {
        _executor.Suspend();
        return (true, "PC entrando em suspensão.");
    }

    public (bool Ok, string Message) ScheduleShutdown(string source) =>
        ScheduleCountdown(PowerCountdownAction.Shutdown, source);

    public (bool Ok, string Message) ScheduleRestart(string source) =>
        ScheduleCountdown(PowerCountdownAction.Restart, source);

    public (bool Ok, string Message) CancelPending(string cancelledBy)
    {
        CancellationTokenSource? ctsToCancel;
        PowerCountdownAction previousAction;

        lock (_lock)
        {
            if (!_state.IsPending)
                return (false, "Nenhum desligamento ou reinício em andamento.");

            previousAction = _state.Action;
            ctsToCancel = _pendingCts;
            _pendingCts = null;
            _state = new PowerCountdownState(PowerCountdownAction.None, 0, "");
        }

        try { ctsToCancel?.Cancel(); } catch { }
        // ctsToCancel é descartado exclusivamente no finally de RunCountdownAsync para evitar ObjectDisposedException

        NotifyStateChanged(new PowerCountdownState(PowerCountdownAction.None, 0, ""));
        var label = previousAction == PowerCountdownAction.Restart ? "Reinício" : "Desligamento";
        return (true, $"{label} cancelado ({cancelledBy}).");
    }

    private (bool Ok, string Message) ScheduleCountdown(PowerCountdownAction action, string source)
    {
        CancellationTokenSource cts;
        PowerCountdownState initial;

        lock (_lock)
        {
            if (_state.IsPending)
            {
                var currentLabel = _state.Action == PowerCountdownAction.Restart ? "reinício" : "desligamento";
                return (false, $"Já existe um {currentLabel} em andamento ({_state.SecondsRemaining}s restantes).");
            }

            cts = new CancellationTokenSource();
            _pendingCts = cts;
            initial = new PowerCountdownState(action, _countdownSeconds, source);
            _state = initial;
        }

        NotifyStateChanged(initial);
        _ = RunCountdownAsync(action, source, cts);

        var verb = action == PowerCountdownAction.Restart ? "Reiniciando" : "Desligando";
        return (true, $"{verb} o PC em {_countdownSeconds} segundos. Você pode cancelar a qualquer momento.");
    }

    private async Task RunCountdownAsync(PowerCountdownAction action, string source, CancellationTokenSource cts)
    {
        try
        {
            for (var remaining = _countdownSeconds; remaining > 0; remaining--)
            {
                await Task.Delay(_tickInterval, cts.Token);

                var nextRemaining = remaining - 1;
                PowerCountdownState nextState;
                lock (_lock)
                {
                    if (_pendingCts != cts || cts.IsCancellationRequested)
                        return;

                    nextState = nextRemaining > 0
                        ? new PowerCountdownState(action, nextRemaining, source)
                        : new PowerCountdownState(PowerCountdownAction.None, 0, "");
                    _state = nextState;

                    if (nextRemaining == 0)
                        _pendingCts = null;
                }

                NotifyStateChanged(nextState);
            }

            if (cts.IsCancellationRequested)
                return;

            if (action == PowerCountdownAction.Shutdown)
                _executor.ShutdownNow();
            else if (action == PowerCountdownAction.Restart)
                _executor.RestartNow();

            ActionExecuted?.Invoke(action, source);
        }
        catch (OperationCanceledException)
        {
            // Cancelado com segurança
        }
        finally
        {
            try { cts.Dispose(); } catch { }
        }
    }

    private void NotifyStateChanged(PowerCountdownState state)
    {
        try { StateChanged?.Invoke(state); } catch { }
    }

    public void Dispose()
    {
        CancelPending("encerramento");
    }
}
