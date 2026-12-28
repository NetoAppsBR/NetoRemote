using System.Collections.Concurrent;

namespace NetoRemote.Core.Diagnostics;

public sealed record ConnectionHeaderSnapshot(
    DateTimeOffset TimestampUtc,
    string Transport,
    int LocalPort,
    string Path,
    string RemoteIp,
    string? Host,
    string? Origin,
    string? TailscaleUserLogin,
    string? TailscaleUserName,
    string? ForwardedFor,
    string? ForwardedProto,
    string? UserAgent);

/// <summary>
/// Ring buffer de diagnósticos de cabeçalhos reais recebidos (HTTP e WebSocket),
/// útil na Fase 0 para inspecionar cabeçalhos do Tailscale Serve sem registrar tokens ou cookies.
/// </summary>
public sealed class ConnectionHeaderLog
{
    private readonly ConcurrentQueue<ConnectionHeaderSnapshot> _entries = new();
    private readonly int _maxEntries;

    public ConnectionHeaderLog(int maxEntries = 100)
    {
        _maxEntries = Math.Max(10, maxEntries);
    }

    public void Record(ConnectionHeaderSnapshot snapshot)
    {
        _entries.Enqueue(snapshot);
        while (_entries.Count > _maxEntries && _entries.TryDequeue(out _))
        {
        }
    }

    public IReadOnlyList<ConnectionHeaderSnapshot> GetRecent() => _entries.ToArray();
}
