namespace NetoRemote.Core.Power;

public enum PowerCountdownAction
{
    None,
    Shutdown,
    Restart
}

public sealed record PowerCountdownState(
    PowerCountdownAction Action,
    int SecondsRemaining,
    string Source)
{
    public bool IsPending => Action != PowerCountdownAction.None && SecondsRemaining > 0;
}

public interface IPowerExecutor
{
    void LockWorkStation();
    void Suspend();
    void ShutdownNow();
    void RestartNow();
}
