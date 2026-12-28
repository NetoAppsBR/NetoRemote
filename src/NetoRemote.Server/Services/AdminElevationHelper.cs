using System.Diagnostics;

namespace NetoRemote.Server.Services;

/// <summary>
/// Gerencia a opção DESLIGADA por padrão "Controlar janelas de administrador" (Seção 11, Fase 6).
/// Cria ou remove a tarefa agendada de logon com privilégios máximos (/RL HIGHEST) mediante confirmação UAC.
/// Tela do UAC e tela de bloqueio continuam fora do escopo.
/// </summary>
public static class AdminElevationHelper
{
    public const string TaskName = "NetoRemote_AdminStart";

    public static (bool Ok, string Message) SetAdminStartupTask(bool enable, string exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
            return (false, "Executável do NetoRemote não encontrado para registrar a tarefa.");

        var schtasks = Path.Combine(Environment.SystemDirectory, "schtasks.exe");
        var args = enable
            ? $"/Create /TN \"{TaskName}\" /TR \"\\\"{exePath}\\\"\" /SC ONLOGON /RL HIGHEST /F"
            : $"/Delete /TN \"{TaskName}\" /F";

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = schtasks,
                Arguments = args,
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            };

            using var proc = Process.Start(psi);
            if (proc is null)
                return (false, "Não foi possível iniciar o agendador de tarefas.");

            proc.WaitForExit(15_000);
            if (proc.ExitCode == 0)
            {
                return enable
                    ? (true, "Modo administrador ativado no início do Windows. Reinicie o NetoRemote pela bandeja para aplicar. Apps abertos pelos atalhos continuam sem elevação.")
                    : (true, "Modo administrador desativado. O NetoRemote voltará a rodar sem elevação no próximo início.");
            }

            return (false, $"O Windows recusou ou cancelou a alteração (código {proc.ExitCode}).");
        }
        catch (Exception ex)
        {
            return (false, $"Alteração cancelada ou bloqueada pelo UAC: {ex.Message}");
        }
    }
}
