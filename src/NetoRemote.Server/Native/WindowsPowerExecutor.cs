using System.Diagnostics;
using NetoRemote.Core.Power;
using Windows.Win32;

namespace NetoRemote.Server.Native;

/// <summary>
/// Executor real de energia no Windows.
/// Usa /t 0 APENAS após a contagem interna de 30s do PowerManager (nunca /t 30).
/// </summary>
public sealed class WindowsPowerExecutor : IPowerExecutor
{
    public void LockWorkStation()
    {
        PInvoke.LockWorkStation();
    }

    public void Suspend()
    {
        PInvoke.SetSuspendState(false, false, false);
    }

    public void ShutdownNow()
    {
        RunShutdownCommand("/s /t 0");
    }

    public void RestartNow()
    {
        RunShutdownCommand("/r /t 0");
    }

    private static void RunShutdownCommand(string arguments)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = Path.Combine(Environment.SystemDirectory, "shutdown.exe"),
            Arguments = arguments,
            UseShellExecute = false,
            CreateNoWindow = true
        });
    }
}
