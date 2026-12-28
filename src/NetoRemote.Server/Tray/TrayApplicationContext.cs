using System.Diagnostics;
using System.Drawing;

namespace NetoRemote.Server.Tray;

public sealed class TrayApplicationContext : ApplicationContext
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ToolStripMenuItem _pauseMenuItem;
    private readonly Action _onOpenPanel;
    private readonly Action _onPairPhone;
    private readonly Func<bool> _onTogglePause;
    private readonly Action _onOpenLogs;
    private readonly Action _onRestart;
    private readonly Action _onExit;

    public TrayApplicationContext(
        Action onOpenPanel,
        Action onPairPhone,
        Func<bool> onTogglePause,
        Action onOpenLogs,
        Action onRestart,
        Action onExit)
    {
        _onOpenPanel = onOpenPanel;
        _onPairPhone = onPairPhone;
        _onTogglePause = onTogglePause;
        _onOpenLogs = onOpenLogs;
        _onRestart = onRestart;
        _onExit = onExit;

        var menu = new ContextMenuStrip();
        menu.Items.Add("Abrir painel", null, (_, _) => _onOpenPanel());
        menu.Items.Add("Parear celular", null, (_, _) => _onPairPhone());
        menu.Items.Add(new ToolStripSeparator());

        _pauseMenuItem = new ToolStripMenuItem("Pausar controle");
        _pauseMenuItem.Click += (_, _) =>
        {
            var paused = _onTogglePause();
            _pauseMenuItem.Text = paused ? "Retomar controle" : "Pausar controle";
            ShowNotification("NetoRemote", paused ? "Controle remoto pausado." : "Controle remoto retomado.");
        };
        menu.Items.Add(_pauseMenuItem);

        menu.Items.Add("Ver logs", null, (_, _) => _onOpenLogs());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Reiniciar", null, (_, _) => RestartApp());
        menu.Items.Add("Sair", null, (_, _) => ExitApp());

        _notifyIcon = new NotifyIcon
        {
            Icon = LoadTrayIcon(),
            Text = "NetoRemote — Controle remoto do PC",
            ContextMenuStrip = menu,
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) => _onOpenPanel();
    }

    public void ShowNotification(string title, string message, ToolTipIcon icon = ToolTipIcon.Info)
    {
        try
        {
            _notifyIcon.ShowBalloonTip(4000, title, message, icon);
        }
        catch { }
    }

    private void RestartApp()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _onRestart();
    }

    private void ExitApp()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _onExit();
        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
        }
        base.Dispose(disposing);
    }

    private static Icon LoadTrayIcon()
    {
        try
        {
            var icoPath = Path.Combine(AppContext.BaseDirectory, "Assets", "netoremote.ico");
            if (File.Exists(icoPath))
            {
                return new Icon(icoPath, new Size(32, 32));
            }

            if (!string.IsNullOrWhiteSpace(Environment.ProcessPath) && File.Exists(Environment.ProcessPath))
            {
                var associated = Icon.ExtractAssociatedIcon(Environment.ProcessPath);
                if (associated is not null)
                {
                    return associated;
                }
            }
        }
        catch
        {
            // Cai no ícone padrão caso haja falha de leitura
        }

        return CreateProgrammaticIcon();
    }

    private static Icon CreateProgrammaticIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.FromArgb(11, 14, 20));
        using var blueBrush = new SolidBrush(Color.FromArgb(29, 78, 216));
        g.FillEllipse(blueBrush, 2, 2, 28, 28);
        using var whiteBrush = new SolidBrush(Color.White);
        g.FillPolygon(whiteBrush, new[] { new Point(12, 9), new Point(23, 16), new Point(12, 23) });
        var hIcon = bmp.GetHicon();
        return Icon.FromHandle(hIcon);
    }

    public static void OpenUrlInBrowser(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
        }
        catch { }
    }
}
