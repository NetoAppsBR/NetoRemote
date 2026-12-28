using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using NetoRemote.Core.Config;
using NetoRemote.Core.Media;
using NetoRemote.Core.Security;

namespace NetoRemote.Server.Services;

/// <summary>
/// Gerencia a conexão WebSocket local (127.0.0.1:47801) com a extensão do navegador (Brave/Chrome/Edge).
/// Valida Origin com ID fixo + token pareado na primeira mensagem, rastreia abas abertas
/// e envia comandos com resposta correlacionada por requestId.
/// </summary>
public sealed class ExtensionHubService
{
    private readonly ConfigStore _configStore;
    private readonly TokenService _tokenService;
    private readonly ILogger<ExtensionHubService> _logger;
    private readonly object _wsLock = new();
    private readonly ConcurrentDictionary<string, TaskCompletionSource<ExtensionCommandResult>> _pending = new();

    private WebSocket? _activeSocket;
    private string? _activeExtensionId;
    private SemaphoreSlim? _sendLock;
    private TaskCompletionSource<bool>? _refreshWaiter;
    private List<ExtensionTabState> _tabs = [];
    private DateTimeOffset _lastUpdateUtc = DateTimeOffset.MinValue;

    public ExtensionHubService(
        ConfigStore configStore,
        TokenService tokenService,
        ILogger<ExtensionHubService> logger)
    {
        _configStore = configStore;
        _tokenService = tokenService;
        _logger = logger;
    }

    public event Action? TabsChanged;

    public bool IsConnected
    {
        get
        {
            lock (_wsLock) return _activeSocket is not null && _activeSocket.State == WebSocketState.Open;
        }
    }

    public IReadOnlyList<ExtensionTabState> GetTabs()
    {
        lock (_wsLock)
        {
            // A extensão envia heartbeat a cada 20 s. Se esse heartbeat parar, não
            // continue roteando mídia para uma aba com estado antigo por vários minutos.
            // A janela de 60 s tolera atrasos do service worker, mas invalida logo um
            // estado que não foi renovado pela extensão.
            if (!IsConnected || DateTimeOffset.UtcNow - _lastUpdateUtc > TimeSpan.FromSeconds(60))
                return [];
            return _tabs.ToArray();
        }
    }

    public bool HasVisibleSkipAd() => GetTabs().Any(t => t.AdSkipAvailable);

    public async Task HandleWebSocketAsync(HttpContext ctx, CancellationToken ct)
    {
        var originCheck = OriginHostValidator.ValidateExtensionWebSocket(
            ctx.Request.Headers.Host.ToString(),
            ctx.Request.Headers.Origin.ToString(),
            _configStore.Current.ExtensionFixedId);

        if (!originCheck.Allowed)
        {
            _logger.LogWarning("Conexão de extensão rejeitada: {Reason}", originCheck.Reason);
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
        var buffer = new byte[8192];
        using var ms = new MemoryStream();

        try
        {
            using var authTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            authTimeout.CancelAfter(TimeSpan.FromSeconds(5));

            var first = await ReceiveTextAsync(ws, buffer, ms, authTimeout.Token);
            if (first is null) return;

            using var authDoc = JsonDocument.Parse(first);
            var type = authDoc.RootElement.TryGetProperty("type", out var tp) ? tp.GetString() : null;
            var token = authDoc.RootElement.TryGetProperty("token", out var tk) ? tk.GetString() : null;

            var extRecord = _tokenService.ValidateExtensionToken(token, _configStore.Current);
            if (type != "ext_auth" || extRecord is null)
            {
                await SendRawAsync(ws, null, new { type = "auth_fail", error = "Token de extensão inválido." }, ct);
                await ws.CloseAsync((WebSocketCloseStatus)4001, "Não autorizado", CancellationToken.None);
                return;
            }

            var myLock = new SemaphoreSlim(1, 1);
            lock (_wsLock)
            {
                _activeSocket = ws;
                _activeExtensionId = extRecord.Id;
                _sendLock = myLock;
                _lastUpdateUtc = DateTimeOffset.UtcNow;
            }

            _logger.LogInformation("Extensão do navegador conectada e autenticada ({Browser}).", extRecord.BrowserName);
            await SendRawAsync(ws, myLock, new { type = "auth_ok" }, ct);

            while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
            {
                var raw = await ReceiveTextAsync(ws, buffer, ms, ct);
                if (raw is null) break;

                ProcessMessage(raw, ws, myLock, ct);
            }
        }
        catch (OperationCanceledException) { }
        catch (WebSocketException) { }
        catch (Exception ex)
        {
            _logger.LogWarning("Conexão da extensão encerrada: {Message}", ex.Message);
        }
        finally
        {
            SemaphoreSlim? lockToDispose = null;
            lock (_wsLock)
            {
                if (_activeSocket == ws)
                {
                    _activeSocket = null;
                    _activeExtensionId = null;
                    lockToDispose = _sendLock;
                    _sendLock = null;
                    _tabs = [];
                    _refreshWaiter?.TrySetResult(false);
                    _refreshWaiter = null;
                }
            }

            // Cancela comandos pendentes imediatamente para não esperar timeout de 4s
            foreach (var kvp in _pending)
            {
                if (_pending.TryRemove(kvp.Key, out var tcs))
                    tcs.TrySetResult(new ExtensionCommandResult(false, "A extensão desconectou durante o comando."));
            }

            lockToDispose?.Dispose();
            TabsChanged?.Invoke();
            _logger.LogInformation("Extensão desconectada.");
        }
    }

    public async Task DisconnectExtensionAsync(string extensionId)
    {
        WebSocket? wsToClose = null;
        lock (_wsLock)
        {
            if (_activeSocket is not null && string.Equals(_activeExtensionId, extensionId, StringComparison.Ordinal))
                wsToClose = _activeSocket;
        }

        if (wsToClose is not null && wsToClose.State == WebSocketState.Open)
        {
            try { await wsToClose.CloseAsync((WebSocketCloseStatus)4001, "Extensão revogada", CancellationToken.None); }
            catch { }
        }
    }

    public async Task RequestRefreshAsync(CancellationToken ct = default)
    {
        WebSocket? ws;
        SemaphoreSlim? sLock;
        TaskCompletionSource<bool> waiter;
        lock (_wsLock)
        {
            ws = _activeSocket;
            sLock = _sendLock;
            if (ws is null || ws.State != WebSocketState.Open) return;
            waiter = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _refreshWaiter?.TrySetResult(false);
            _refreshWaiter = waiter;
        }

        try
        {
            await SendRawAsync(ws, sLock, new { type = "refresh_tabs" }, ct);
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromMilliseconds(180));
            await waiter.Task.WaitAsync(timeoutCts.Token);
        }
        catch { }
        finally
        {
            lock (_wsLock)
            {
                if (ReferenceEquals(_refreshWaiter, waiter))
                    _refreshWaiter = null;
            }
        }
    }

    public async Task<ExtensionCommandResult> SendCommandAsync(int tabId, string action, CancellationToken ct = default)
    {
        WebSocket? ws;
        SemaphoreSlim? sLock;
        lock (_wsLock) { ws = _activeSocket; sLock = _sendLock; }
        if (ws is null || ws.State != WebSocketState.Open)
            return new ExtensionCommandResult(false, "Extensão do navegador não está conectada.");

        var requestId = Guid.NewGuid().ToString("N");
        var tcs = new TaskCompletionSource<ExtensionCommandResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[requestId] = tcs;

        try
        {
            await SendRawAsync(ws, sLock, new { type = "command", requestId, tabId, action }, ct);
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(4));
            return await tcs.Task.WaitAsync(timeoutCts.Token);
        }
        catch (OperationCanceledException)
        {
            return new ExtensionCommandResult(false, "A extensão não respondeu a tempo.");
        }
        finally
        {
            _pending.TryRemove(requestId, out _);
        }
    }

    private void ProcessMessage(string raw, WebSocket ws, SemaphoreSlim sendLock, CancellationToken ct)
    {
        try
        {
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            var type = root.TryGetProperty("type", out var tp) ? tp.GetString() : null;

            if (type == "ping")
            {
                lock (_wsLock) _lastUpdateUtc = DateTimeOffset.UtcNow;
                _ = SendRawAsync(ws, sendLock, new { type = "pong" }, ct);
                return;
            }

            if (type == "tabs_update" && root.TryGetProperty("tabs", out var tabsEl) && tabsEl.ValueKind == JsonValueKind.Array)
            {
                var nextTabs = new List<ExtensionTabState>();
                foreach (var t in tabsEl.EnumerateArray())
                {
                    var tabId = t.TryGetProperty("tabId", out var idEl) && idEl.TryGetInt32(out var id) ? id : 0;
                    if (tabId == 0) continue;
                    var winId = t.TryGetProperty("windowId", out var wEl) && wEl.TryGetInt32(out var wid) ? wid : 0;
                    var site = t.TryGetProperty("site", out var sEl) ? sEl.GetString() ?? "web" : "web";
                    var title = t.TryGetProperty("title", out var ttEl) ? ttEl.GetString() ?? site : site;
                    var playing = t.TryGetProperty("playing", out var pEl) && pEl.ValueKind == JsonValueKind.True;
                    var hasAudio = t.TryGetProperty("hasAudio", out var aEl) && aEl.ValueKind == JsonValueKind.True;
                    var adSkip = t.TryGetProperty("adSkipAvailable", out var adEl) && adEl.ValueKind == JsonValueKind.True;
                    var still = t.TryGetProperty("stillWatchingVisible", out var swEl) && swEl.ValueKind == JsonValueKind.True;
                    var focused = t.TryGetProperty("isFocused", out var fEl) && fEl.ValueKind == JsonValueKind.True;

                    nextTabs.Add(new ExtensionTabState(tabId, winId, site, title, playing, hasAudio, adSkip, still, focused, DateTimeOffset.UtcNow));
                }

                TaskCompletionSource<bool>? waiter;
                lock (_wsLock)
                {
                    _tabs = nextTabs;
                    _lastUpdateUtc = DateTimeOffset.UtcNow;
                    waiter = _refreshWaiter;
                    _refreshWaiter = null;
                }
                waiter?.TrySetResult(true);
                TabsChanged?.Invoke();
                return;
            }

            if (type == "command_result")
            {
                var reqId = root.TryGetProperty("requestId", out var rEl) ? rEl.GetString() : null;
                if (!string.IsNullOrEmpty(reqId) && _pending.TryRemove(reqId, out var tcs))
                {
                    var ok = root.TryGetProperty("ok", out var okEl) && okEl.ValueKind == JsonValueKind.True;
                    var message = root.TryGetProperty("message", out var mEl) ? mEl.GetString() ?? "" : "";
                    var needsKey = root.TryGetProperty("needsServerKey", out var nkEl) && nkEl.ValueKind == JsonValueKind.True;
                    var needsFs = root.TryGetProperty("needsServerFullscreenKey", out var nfsEl) && nfsEl.ValueKind == JsonValueKind.True;
                    var key = root.TryGetProperty("key", out var kEl) ? kEl.GetString() : null;
                    tcs.TrySetResult(new ExtensionCommandResult(ok, message, needsKey, needsFs, key));
                }
            }
        }
        catch { }
    }

    private static async Task<string?> ReceiveTextAsync(WebSocket ws, byte[] buffer, MemoryStream ms, CancellationToken ct)
    {
        ms.SetLength(0);
        WebSocketReceiveResult res;
        do
        {
            res = await ws.ReceiveAsync(buffer, ct);
            if (res.MessageType == WebSocketMessageType.Close) return null;
            if (res.MessageType == WebSocketMessageType.Text)
            {
                ms.Write(buffer, 0, res.Count);
                if (ms.Length > 65_536) return null;
            }
        } while (!res.EndOfMessage);

        return Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
    }

    private static async Task SendRawAsync(WebSocket ws, SemaphoreSlim? sendLock, object payload, CancellationToken ct)
    {
        if (ws.State != WebSocketState.Open) return;
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));
        if (sendLock is null)
        {
            try { await ws.SendAsync(bytes, WebSocketMessageType.Text, true, ct); } catch { }
            return;
        }

        try
        {
            await sendLock.WaitAsync(ct);
            try
            {
                if (ws.State == WebSocketState.Open)
                    await ws.SendAsync(bytes, WebSocketMessageType.Text, true, ct);
            }
            finally
            {
                sendLock.Release();
            }
        }
        catch { }
    }
}
