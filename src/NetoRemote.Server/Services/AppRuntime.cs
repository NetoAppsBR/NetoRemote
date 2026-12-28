using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using NetoRemote.Core.Audio;
using NetoRemote.Core.Config;
using NetoRemote.Core.Diagnostics;
using NetoRemote.Core.Input;
using NetoRemote.Core.Protocol;
using NetoRemote.Core.Security;
using NetoRemote.Core.Sinric;

namespace NetoRemote.Server.Services;

/// <summary>
/// Coordena estado global do servidor: sessões WebSocket do celular, pausa de controle,
/// broadcast de estado (volume, mídia, janela elevada, desligamento) e despacho de comandos.
/// </summary>
public sealed class AppRuntime
{
    private sealed record PhoneSession(WebSocket Socket, string DeviceId, InputStateTracker Tracker, SemaphoreSlim SendLock);

    private readonly ConfigStore _configStore;
    private readonly TokenService _tokenService;
    private readonly ISecretProtector _secretProtector;
    private readonly IInputInjector _input;
    private readonly IVolumeService _volume;
    private readonly ILogger<AppRuntime> _logger;
    private readonly ConcurrentDictionary<string, PhoneSession> _phoneSessions = new();
    private readonly ScrollAdapter _scrollAdapter = new();
    private string? _cachedScrollProcess;
    private long _cachedScrollProcessAtMs;

    private volatile bool _isPaused;

    public AppRuntime(
        ConfigStore configStore,
        TokenService tokenService,
        ISecretProtector secretProtector,
        IInputInjector input,
        IVolumeService volume,
        ConnectionHeaderLog headerLog,
        ILogger<AppRuntime> logger)
    {
        _configStore = configStore;
        _tokenService = tokenService;
        _secretProtector = secretProtector;
        _input = input;
        _volume = volume;
        HeaderLog = headerLog;
        _logger = logger;
    }

    public ConfigStore ConfigStore => _configStore;
    public TokenService TokenService => _tokenService;
    public ISecretProtector SecretProtector => _secretProtector;
    public ConnectionHeaderLog HeaderLog { get; }
    public int PhonePort { get; set; } = 47800;
    public int LocalPort { get; set; } = 47801;
    public bool IsPaused => _isPaused;
    public Action<string, string>? OnNotifyUser { get; set; }
    public Func<string, Task<(bool Ok, string Message)>>? OnMediaActionAsync { get; set; }
    public Func<string, Task<(bool Ok, string Message)>>? OnPowerActionAsync { get; set; }
    public Func<Task<(bool Ok, string Message)>>? OnPowerCancelAsync { get; set; }
    public Func<string, Task<(bool Ok, string Message)>>? OnAppLaunchAsync { get; set; }
    public Func<string, Task<(bool Ok, string Message)>>? OnMacroRunAsync { get; set; }
    public Func<string, string?, Task>? OnBrowserActionAsync { get; set; }
    public Func<string, Task>? OnClipboardSendAsync { get; set; }
    public Func<Task<string>>? OnClipboardGetAsync { get; set; }
    public Func<object>? BuildExtendedState { get; set; }

    public bool TogglePause()
    {
        _isPaused = !_isPaused;
        if (_isPaused)
        {
            foreach (var session in _phoneSessions.Values)
            {
                session.Tracker.ReleaseAll(_input);
            }
        }
        _logger.LogInformation("Controle remoto {State}.", _isPaused ? "PAUSADO" : "RETOMADO");
        return _isPaused;
    }

    public async Task HandlePhoneWebSocketAsync(HttpContext ctx, CancellationToken ct)
    {
        using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
        var sessionId = Guid.NewGuid().ToString("N");
        var inputTracker = new InputStateTracker();
        var sendLock = new SemaphoreSlim(1, 1);
        PhoneSession? activeSession = null;
        var buffer = new byte[8192];
        using var ms = new MemoryStream();

        try
        {
            // Exige autenticação na primeira mensagem dentro de 5 segundos (token NUNCA na URL)
            using var authTimeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            authTimeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

            var firstMsg = await ReceiveTextMessageAsync(ws, buffer, ms, 32_768, authTimeoutCts.Token);
            if (firstMsg is null)
            {
                await SafeCloseAsync(ws, (WebSocketCloseStatus)4001, "Timeout de autenticação");
                return;
            }

            var parsedAuth = PhoneProtocol.Parse(firstMsg);
            if (!parsedAuth.IsValid || parsedAuth.Type != "auth")
            {
                await SendJsonLockedAsync(ws, sendLock, new { type = "auth_fail", error = "Primeira mensagem deve ser autenticação." }, ct);
                await SafeCloseAsync(ws, (WebSocketCloseStatus)4001, "Autenticação obrigatória");
                return;
            }

            var token = parsedAuth.GetString("token");
            var device = _tokenService.ValidatePhoneToken(token, _configStore.Current);
            if (device is null)
            {
                await SendJsonLockedAsync(ws, sendLock, new { type = "auth_fail", error = "Token inválido ou aparelho revogado." }, ct);
                await SafeCloseAsync(ws, (WebSocketCloseStatus)4001, "Token inválido");
                return;
            }

            activeSession = new PhoneSession(ws, device.Id, inputTracker, sendLock);
            _phoneSessions[sessionId] = activeSession;
            _configStore.Save();
            _logger.LogInformation("Celular autenticado: {DeviceName} ({DeviceId})", device.Name, device.Id);

            await SendJsonLockedAsync(ws, sendLock, new { type = "auth_ok", deviceId = device.Id }, ct);
            await SendCurrentStateAsync(activeSession, ct);

            while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
            {
                var raw = await ReceiveTextMessageAsync(ws, buffer, ms, 32_768, ct);
                if (raw is null)
                    break;

                var msg = PhoneProtocol.Parse(raw);
                if (!msg.IsValid)
                {
                    await SendJsonLockedAsync(ws, sendLock, new { type = "toast", message = msg.Error ?? "Comando inválido" }, ct);
                    continue;
                }

                await DispatchPhoneMessageAsync(activeSession, msg, ct);
            }
        }
        catch (OperationCanceledException) { }
        catch (WebSocketException) { }
        catch (Exception ex)
        {
            _logger.LogWarning("Sessão WebSocket encerrada com erro: {Message}", ex.Message);
        }
        finally
        {
            // REGRA CRÍTICA: Ao perder a conexão, o servidor SEMPRE solta botões do mouse e teclas presas!
            inputTracker.ReleaseAll(_input);
            if (activeSession is not null)
                _phoneSessions.TryRemove(sessionId, out _);
            sendLock.Dispose();
            _logger.LogInformation("Sessão celular encerrada; teclas/botões soltos com segurança.");
        }
    }

    private async Task DispatchPhoneMessageAsync(
        PhoneSession session,
        ParsedPhoneMessage msg,
        CancellationToken ct)
    {
        var ws = session.Socket;
        var sendLock = session.SendLock;
        var tracker = session.Tracker;

        if (msg.Type == "ping")
        {
            await SendJsonLockedAsync(ws, sendLock, new { type = "pong", ts = msg.GetDouble("ts") ?? 0 }, ct);
            return;
        }

        if (msg.Type == "status_request")
        {
            await SendCurrentStateAsync(session, ct);
            return;
        }

        if (msg.Type == "power_cancel")
        {
            if (OnPowerCancelAsync is not null)
            {
                var res = await OnPowerCancelAsync();
                await SendJsonLockedAsync(ws, sendLock, new { type = "toast", message = res.Message }, ct);
                await BroadcastStateAsync();
            }
            return;
        }

        if (_isPaused)
        {
            await SendJsonLockedAsync(ws, sendLock, new { type = "toast", message = "Controle pausado no PC (bandeja)." }, ct);
            return;
        }

        switch (msg.Type)
        {
            case "mouse_move":
            {
                var dx = Math.Clamp(msg.GetInt("dx") ?? 0, -500, 500);
                var dy = Math.Clamp(msg.GetInt("dy") ?? 0, -500, 500);
                _input.MoveMouseRelative(dx, dy);
                break;
            }
            case "mouse_click":
            {
                var btn = ParseMouseButton(msg.GetString("button"));
                _input.MouseClick(btn);
                break;
            }
            case "mouse_button":
            {
                var btn = ParseMouseButton(msg.GetString("button"));
                var action = msg.GetString("action")?.ToLowerInvariant();
                if (action == "down") tracker.MouseDown(btn, _input);
                else if (action == "up") tracker.MouseUp(btn, _input);
                break;
            }
            case "mouse_scroll":
            {
                var dy = Math.Clamp(msg.GetInt("dy") ?? 0, -1200, 1200);
                var dx = Math.Clamp(msg.GetInt("dx") ?? 0, -1200, 1200);
                var nowMs = Environment.TickCount64;
                if (nowMs - _cachedScrollProcessAtMs >= 120)
                {
                    _cachedScrollProcess = _input.GetWindowUnderCursorInfo()?.ProcessName;
                    _cachedScrollProcessAtMs = nowMs;
                }
                var (adaptedY, adaptedX) = _scrollAdapter.Adapt(dy, dx, _cachedScrollProcess, nowMs);
                if (adaptedY != 0 || adaptedX != 0)
                    _input.MouseScroll(adaptedY, adaptedX);
                break;
            }
            case "text_unicode":
            {
                // NUNCA registrar o texto digitado em log!
                var text = msg.GetString("text");
                if (!string.IsNullOrEmpty(text) && text.Length <= 2000)
                    _input.SendUnicodeText(text);
                break;
            }
            case "key_press":
            {
                var key = msg.GetString("key");
                if (!string.IsNullOrWhiteSpace(key))
                    _input.KeyPress(key);
                break;
            }
            case "key_hold":
            {
                var key = msg.GetString("key");
                var action = msg.GetString("action")?.ToLowerInvariant();
                if (!string.IsNullOrWhiteSpace(key))
                {
                    if (action == "down") tracker.KeyDown(key, _input);
                    else if (action == "up") tracker.KeyUp(key, _input);
                }
                break;
            }
            case "key_combo":
            {
                var keys = msg.GetStringArray("keys");
                if (keys.Count > 0 && keys.Count <= 5)
                    _input.KeyCombo(keys);
                break;
            }
            case "volume_set":
            {
                var vol = msg.GetInt("volume");
                if (vol.HasValue)
                {
                    _volume.SetVolume(vol.Value);
                    await BroadcastStateAsync();
                }
                break;
            }
            case "volume_adjust":
            {
                var delta = msg.GetInt("delta") ?? 0;
                _volume.AdjustVolume(delta);
                await BroadcastStateAsync();
                break;
            }
            case "volume_mute":
            {
                if (msg.GetBool("toggle") == true) _volume.ToggleMute();
                else if (msg.GetBool("mute") is bool m) _volume.SetMute(m);
                await BroadcastStateAsync();
                break;
            }
            case "media_action":
            {
                var action = msg.GetString("action") ?? "";
                if (OnMediaActionAsync is not null)
                {
                    var res = await OnMediaActionAsync(action);
                    if (!string.IsNullOrWhiteSpace(res.Message))
                        await SendJsonLockedAsync(ws, sendLock, new { type = "toast", message = res.Message }, ct);
                    await BroadcastStateAsync();
                }
                else
                {
                    ExecuteBasicWindowsMediaFallback(action);
                }
                break;
            }
            case "browser_action":
            {
                var action = msg.GetString("action") ?? "";
                var url = msg.GetString("url");
                if (OnBrowserActionAsync is not null)
                    await OnBrowserActionAsync(action, url);
                else
                    ExecuteBasicBrowserAction(action);
                break;
            }
            case "presentation_action":
            {
                ExecutePresentationAction(msg.GetString("action") ?? "");
                break;
            }
            case "clipboard_send":
            {
                // NUNCA registrar o conteúdo da área de transferência em log!
                var text = msg.GetString("text") ?? "";
                if (OnClipboardSendAsync is not null && text.Length <= 16_384)
                    await OnClipboardSendAsync(text);
                break;
            }
            case "clipboard_get":
            {
                if (OnClipboardGetAsync is not null)
                {
                    var text = await OnClipboardGetAsync();
                    await SendJsonLockedAsync(ws, sendLock, new { type = "clipboard_value", text }, ct);
                }
                break;
            }
            case "window_list":
            {
                var wins = _input.ListVisibleWindows()
                    .Select(w => new { handle = w.Handle.ToInt64(), title = w.Title, processName = w.ProcessName })
                    .ToList();
                await SendJsonLockedAsync(ws, sendLock, new { type = "windows", items = wins }, ct);
                break;
            }
            case "window_focus":
            {
                var h = msg.GetDouble("handle");
                if (h.HasValue && h.Value != 0)
                {
                    var ok = _input.TryFocusWindowAndVerify((nint)(long)h.Value);
                    await SendJsonLockedAsync(ws, sendLock, new { type = "toast", message = ok ? "Janela focada" : "Não foi possível focar a janela" }, ct);
                }
                break;
            }
            case "app_launch":
            {
                var id = msg.GetString("id") ?? "";
                if (OnAppLaunchAsync is not null)
                {
                    var res = await OnAppLaunchAsync(id);
                    await SendJsonLockedAsync(ws, sendLock, new { type = "toast", message = res.Message }, ct);
                }
                break;
            }
            case "macro_run":
            {
                var id = msg.GetString("id") ?? "";
                if (OnMacroRunAsync is not null)
                {
                    var res = await OnMacroRunAsync(id);
                    await SendJsonLockedAsync(ws, sendLock, new { type = "toast", message = res.Message }, ct);
                }
                break;
            }
            case "power_action":
            {
                var action = msg.GetString("action") ?? "";
                if (OnPowerActionAsync is not null)
                {
                    var res = await OnPowerActionAsync(action);
                    await SendJsonLockedAsync(ws, sendLock, new { type = "toast", message = res.Message }, ct);
                    await BroadcastStateAsync();
                }
                break;
            }
        }

        // Avisa se a janela ativa no PC for elevada (UIPI)
        if (_input.IsForegroundWindowElevated())
        {
            await SendCurrentStateAsync(session, ct);
        }
    }

    private void ExecuteBasicWindowsMediaFallback(string action)
    {
        switch (action.ToLowerInvariant())
        {
            case "play":
            case "pause":
                _input.KeyPress("media_play_pause");
                break;
            case "next":
                _input.KeyPress("media_next");
                break;
            case "previous":
                _input.KeyPress("media_prev");
                break;
            case "fullscreen":
                _input.KeyPress("f");
                break;
        }
    }

    private void ExecuteBasicBrowserAction(string action)
    {
        switch (action.ToLowerInvariant())
        {
            case "back": _input.KeyCombo(["alt", "left"]); break;
            case "forward": _input.KeyCombo(["alt", "right"]); break;
            case "refresh": _input.KeyPress("f5"); break;
            case "new_tab": _input.KeyCombo(["ctrl", "t"]); break;
            case "close_tab": _input.KeyCombo(["ctrl", "w"]); break;
            case "next_tab": _input.KeyCombo(["ctrl", "tab"]); break;
        }
    }

    private void ExecutePresentationAction(string action)
    {
        switch (action.ToLowerInvariant())
        {
            case "prev": _input.KeyPress("left"); break;
            case "next": _input.KeyPress("right"); break;
            case "start": _input.KeyPress("f5"); break;
            case "black": _input.KeyPress("b"); break;
            case "exit": _input.KeyPress("esc"); break;
        }
    }

    public async Task BroadcastStateAsync()
    {
        var payload = BuildStatePayload();
        foreach (var session in _phoneSessions.Values)
        {
            await SendJsonLockedAsync(session.Socket, session.SendLock, payload, CancellationToken.None);
        }
    }

    public async Task BroadcastToastAsync(string message)
    {
        var payload = new { type = "toast", message };
        foreach (var session in _phoneSessions.Values)
        {
            await SendJsonLockedAsync(session.Socket, session.SendLock, payload, CancellationToken.None);
        }
    }

    /// <summary>
    /// Desconecta com código 4001 APENAS as sessões pertencentes ao aparelho revogado,
    /// preservando outros aparelhos pareados conectados.
    /// </summary>
    public async Task DisconnectDeviceAsync(string deviceId)
    {
        foreach (var session in _phoneSessions.Values)
        {
            if (string.Equals(session.DeviceId, deviceId, StringComparison.Ordinal))
            {
                await SafeCloseAsync(session.Socket, (WebSocketCloseStatus)4001, "Aparelho revogado");
            }
        }
    }

    private async Task SendCurrentStateAsync(PhoneSession session, CancellationToken ct)
    {
        await SendJsonLockedAsync(session.Socket, session.SendLock, BuildStatePayload(), ct);
    }

    private object BuildStatePayload()
    {
        if (BuildExtendedState is not null)
            return BuildExtendedState();

        var vol = _volume.GetState();
        var cfg = _configStore.Current;
        return new
        {
            type = "state",
            volume = vol.LevelPercent,
            muted = vol.IsMuted,
            elevatedWindow = _input.IsForegroundWindowElevated(),
            shutdownPending = false,
            shutdownSecondsRemaining = 0,
            shutdownAction = "",
            nowPlayingTitle = "",
            nowPlayingSource = "",
            adSkipAvailable = false,
            apps = cfg.Apps.Select(a => new { id = a.Id, name = a.Name, icon = a.Icon }),
            macros = cfg.Macros.Select(m => new { id = m.Id, name = m.Name, icon = m.Icon })
        };
    }

    private static MouseButtonKind ParseMouseButton(string? btn) => btn?.ToLowerInvariant() switch
    {
        "right" => MouseButtonKind.Right,
        "middle" => MouseButtonKind.Middle,
        _ => MouseButtonKind.Left
    };

    private static async Task<string?> ReceiveTextMessageAsync(
        WebSocket ws, byte[] buffer, MemoryStream ms, int maxBytes, CancellationToken ct)
    {
        ms.SetLength(0);
        WebSocketReceiveResult res;
        do
        {
            res = await ws.ReceiveAsync(buffer, ct);
            if (res.MessageType == WebSocketMessageType.Close)
                return null;
            if (res.MessageType == WebSocketMessageType.Text)
            {
                ms.Write(buffer, 0, res.Count);
                if (ms.Length > maxBytes)
                    return null;
            }
        } while (!res.EndOfMessage);

        return Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
    }

    private static async Task SendJsonLockedAsync(WebSocket ws, SemaphoreSlim sendLock, object obj, CancellationToken ct)
    {
        if (ws.State != WebSocketState.Open) return;
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(obj));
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

    private static async Task SafeCloseAsync(WebSocket ws, WebSocketCloseStatus status, string desc)
    {
        try
        {
            if (ws.State == WebSocketState.Open || ws.State == WebSocketState.CloseReceived)
                await ws.CloseAsync(status, desc, CancellationToken.None);
        }
        catch { }
    }
}
