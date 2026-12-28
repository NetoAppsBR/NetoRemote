using System.Text;
using System.Text.RegularExpressions;

namespace NetoRemote.Server.Native;

/// <summary>
/// Logger em arquivo com rotação diária e limite de 14 arquivos / 5 MB por arquivo.
/// Nunca registra texto digitado, área de transferência nem segredos (redige tokens de sessão).
/// </summary>
public sealed partial class RollingFileLoggerProvider : ILoggerProvider
{
    [GeneratedRegex(@"(session|token|password|secret|appkey)=[^&\s]+", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex SensitiveQueryRegex();

    private readonly string _logDir;
    private readonly object _lock = new();

    public RollingFileLoggerProvider(string logDir)
    {
        _logDir = logDir;
        Directory.CreateDirectory(_logDir);
        CleanupOldLogs();
    }

    public ILogger CreateLogger(string categoryName) => new RollingFileLogger(categoryName, this);

    internal static string SanitizeLine(string text) =>
        SensitiveQueryRegex().Replace(text, "$1=[REDACTED]");

    internal void WriteLine(string line)
    {
        var safeLine = SanitizeLine(line);
        lock (_lock)
        {
            try
            {
                var path = Path.Combine(_logDir, $"netoremote-{DateTime.Now:yyyy-MM-dd}.log");
                if (File.Exists(path) && new FileInfo(path).Length > 5 * 1024 * 1024)
                {
                    var rotated = Path.Combine(_logDir, $"netoremote-{DateTime.Now:yyyy-MM-dd-HHmmss}.log");
                    File.Move(path, rotated, overwrite: true);
                    CleanupOldLogs();
                }

                File.AppendAllText(path, safeLine + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }
    }

    private void CleanupOldLogs()
    {
        try
        {
            var files = new DirectoryInfo(_logDir)
                .GetFiles("netoremote-*.log")
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .Skip(14)
                .ToList();

            foreach (var f in files)
            {
                try { f.Delete(); } catch { }
            }
        }
        catch { }
    }

    public void Dispose() { }

    private sealed class RollingFileLogger(string category, RollingFileLoggerProvider provider) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            var msg = formatter(state, exception);
            var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [{logLevel}] [{category}] {msg}";
            if (exception is not null)
                line += $" | {exception.GetType().Name}: {exception.Message}";
            provider.WriteLine(line);
        }
    }
}
