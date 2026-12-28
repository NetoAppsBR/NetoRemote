using System.Diagnostics;
using System.Net;
using System.Text.Json;
using NetoRemote.Core.Audio;
using NetoRemote.Core.Config;
using NetoRemote.Core.Diagnostics;
using NetoRemote.Core.Input;
using NetoRemote.Core.Macros;
using NetoRemote.Core.Media;
using NetoRemote.Core.Players;
using NetoRemote.Core.Power;
using NetoRemote.Core.Security;
using NetoRemote.Core.Sinric;
using NetoRemote.Server.Native;
using NetoRemote.Server.Services;
using NetoRemote.Server.Tray;

namespace NetoRemote.Server;

internal static class Program
{
    private static readonly string DataDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NetoRemote");

    private const string SingleInstanceMutexName = "Local\\NetoRemote_SingleInstance";
    private const string OpenPanelEventName = "Local\\NetoRemote_OpenPanel";

    private static readonly string LogsDir = Path.Combine(DataDir, "logs");

    [STAThread]
    private static void Main(string[] args)
    {
        using var singleInstance = new Mutex(true, SingleInstanceMutexName, out var createdNew);
        if (!createdNew)
        {
            try
            {
                using var existingEvent = EventWaitHandle.OpenExisting(OpenPanelEventName);
                existingEvent.Set();
            }
            catch { }
            return;
        }

        var mutexReleased = false;
        void ReleaseSingleInstanceMutex()
        {
            if (mutexReleased) return;
            mutexReleased = true;
            try { singleInstance.ReleaseMutex(); } catch { }
            try { singleInstance.Dispose(); } catch { }
        }

        var openPanelOnStart = args.Any(a => string.Equals(a, "--open-panel", StringComparison.OrdinalIgnoreCase));

        Directory.CreateDirectory(DataDir);
        Directory.CreateDirectory(LogsDir);

        var configStore = new ConfigStore(Path.Combine(DataDir, "config.json"));

        var phonePort = PortResolver.FindAvailablePort(configStore.Current.PhonePort, bindAllInterfaces: true);
        var localPort = PortResolver.FindAvailablePort(configStore.Current.LocalPort, avoidPort: phonePort, bindAllInterfaces: false);
        if (phonePort != configStore.Current.PhonePort || localPort != configStore.Current.LocalPort)
        {
            configStore.Update(c =>
            {
                c.PhonePort = phonePort;
                c.LocalPort = localPort;
            });
        }

        var builder = WebApplication.CreateBuilder(args);
        builder.Logging.ClearProviders();
        builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
        builder.Logging.AddProvider(new RollingFileLoggerProvider(LogsDir));

        builder.WebHost.ConfigureKestrel(options =>
        {
            // Porta do celular: aceita conexões da rede local Wi-Fi/LAN (filtrada para IPs privados no middleware)
            options.Listen(IPAddress.Any, phonePort);
            // Porta do painel e extensão: SEMPRE apenas 127.0.0.1 (nunca exposta na rede)
            options.Listen(IPAddress.Loopback, localPort);
        });

        var headerLog = new ConnectionHeaderLog();
        var tokenService = new TokenService();
        var secretProtector = new DpapiSecretProtector();
        var inputInjector = new Win32InputInjector();
        var volumeService = new CoreAudioVolumeService();
        var powerExecutor = new WindowsPowerExecutor();
        var powerManager = new PowerManager(powerExecutor, countdownSeconds: 30);

        builder.Services.AddSingleton(configStore);
        builder.Services.AddSingleton(headerLog);
        builder.Services.AddSingleton(tokenService);
        builder.Services.AddSingleton<ISecretProtector>(secretProtector);
        builder.Services.AddSingleton<IInputInjector>(inputInjector);
        builder.Services.AddSingleton<IVolumeService>(volumeService);
        builder.Services.AddSingleton<IPowerExecutor>(powerExecutor);
        builder.Services.AddSingleton(powerManager);
        builder.Services.AddSingleton<ExtensionHubService>();
        builder.Services.AddSingleton<VlcHttpClient>();
        builder.Services.AddSingleton<SmtcMediaService>();
        builder.Services.AddSingleton<MediaOrchestrator>();
        builder.Services.AddSingleton<StaClipboardService>();
        builder.Services.AddSingleton<IAppLauncher, WindowsAppLauncher>();
        builder.Services.AddSingleton<MacroEngine>();
        builder.Services.AddSingleton<AppRuntime>();
        builder.Services.AddSingleton(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<SinricProClient>>();
            var rt = sp.GetRequiredService<AppRuntime>();
            var media = sp.GetRequiredService<MediaOrchestrator>();
            var dispatcher = new SinricCommandDispatcher(
                volumeService,
                powerManager,
                async (action, ct) =>
                {
                    var r = await media.ExecuteMediaActionAsync(action, ct);
                    return new MediaDispatchResult(r.Ok, r.Message);
                },
                () => media.IsAdSkipVisible());

            return new SinricProClient(logger, async (cmd, ct) =>
            {
                var resp = await dispatcher.HandleAsync(cmd, ct);
                _ = rt.BroadcastStateAsync();
                return resp;
            });
        });

        var app = builder.Build();
        var runtime = app.Services.GetRequiredService<AppRuntime>();
        runtime.PhonePort = phonePort;
        runtime.LocalPort = localPort;

        app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(20) });

        // Middleware 1: Registro de cabeçalhos reais (HTTP/WS) sem segredos + separação estrita de portas
        app.Use(async (ctx, next) =>
        {
            headerLog.Record(new ConnectionHeaderSnapshot(
                DateTimeOffset.UtcNow,
                ctx.WebSockets.IsWebSocketRequest ? "WS" : "HTTP",
                ctx.Connection.LocalPort,
                ctx.Request.Path.ToString(),
                ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                ctx.Request.Headers.Host.ToString(),
                ctx.Request.Headers.Origin.ToString(),
                ctx.Request.Headers["X-Forwarded-For"].ToString(),
                ctx.Request.Headers["X-Forwarded-Proto"].ToString(),
                ctx.Request.Headers.UserAgent.ToString()));

            var path = ctx.Request.Path.Value ?? "/";
            var isPhonePort = ctx.Connection.LocalPort == phonePort;
            var isLocalPort = ctx.Connection.LocalPort == localPort;

            // REGRA CRÍTICA: Painel, APIs admin e diagnóstico NUNCA acessíveis na porta do celular
            if (isPhonePort && !OriginHostValidator.IsPathAllowedOnPhonePort(path))
            {
                ctx.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            // Validação de IP privado, Origin e Host em todas as conexões
            if (isPhonePort)
            {
                var isMutating = ctx.WebSockets.IsWebSocketRequest ||
                                 !HttpMethods.IsGet(ctx.Request.Method) && !HttpMethods.IsHead(ctx.Request.Method);
                var netInfo = LocalNetworkHelper.QueryLocalNetwork();
                var allowedHosts = LocalNetworkHelper.BuildAllowedHosts(netInfo);
                var check = OriginHostValidator.ValidatePhoneRequest(
                    ctx.Request.Headers.Host.ToString(),
                    ctx.Request.Headers.Origin.ToString(),
                    ctx.Connection.RemoteIpAddress,
                    allowedHosts,
                    isMutating,
                    configStore.Current);
                if (!check.Allowed)
                {
                    ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                    await ctx.Response.WriteAsJsonAsync(new { error = check.Reason });
                    return;
                }
            }
            else if (isLocalPort &&
                     !path.StartsWith("/ws/extension", StringComparison.OrdinalIgnoreCase) &&
                     !path.StartsWith("/api/extension/pair", StringComparison.OrdinalIgnoreCase))
            {
                var isMutating = !HttpMethods.IsGet(ctx.Request.Method) && !HttpMethods.IsHead(ctx.Request.Method);
                var check = OriginHostValidator.ValidateLocalPanelRequest(
                    ctx.Request.Headers.Host.ToString(),
                    ctx.Request.Headers.Origin.ToString(),
                    localPort,
                    isMutating);
                if (!check.Allowed)
                {
                    ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                    await ctx.Response.WriteAsJsonAsync(new { error = check.Reason });
                    return;
                }
            }

            await next();
        });

        MapPhoneRoutes(app, phonePort, configStore, tokenService, runtime);
        MapPanelRoutes(app, localPort, configStore, tokenService, secretProtector, runtime, headerLog);
        MapExtensionRoutes(app, localPort, configStore, tokenService);

        var mediaOrchestrator = app.Services.GetRequiredService<MediaOrchestrator>();
        var extHub = app.Services.GetRequiredService<ExtensionHubService>();
        var clipboardService = app.Services.GetRequiredService<StaClipboardService>();
        var appLauncher = app.Services.GetRequiredService<IAppLauncher>();
        var macroEngine = app.Services.GetRequiredService<MacroEngine>();

        extHub.TabsChanged += () =>
        {
            _ = Task.Run(async () =>
            {
                await mediaOrchestrator.RefreshSummaryAsync();
                await runtime.BroadcastStateAsync();
            });
        };

        runtime.OnMediaActionAsync = action => mediaOrchestrator.ExecuteMediaActionAsync(action);
        runtime.OnClipboardSendAsync = text => clipboardService.SetTextAsync(text);
        runtime.OnClipboardGetAsync = () => clipboardService.GetTextAsync();
        runtime.OnAppLaunchAsync = id => Task.FromResult(appLauncher.LaunchRegistered(id, configStore.Current));
        runtime.OnMacroRunAsync = id => macroEngine.RunRegisteredAsync(id, configStore.Current);
        runtime.OnBrowserActionAsync = (action, url) =>
        {
            if (string.Equals(action, "navigate", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(url))
            {
                appLauncher.OpenSafeBrowserUrl(url);
                return Task.CompletedTask;
            }
            switch (action.ToLowerInvariant())
            {
                case "back": inputInjector.KeyCombo(["alt", "left"]); break;
                case "forward": inputInjector.KeyCombo(["alt", "right"]); break;
                case "refresh": inputInjector.KeyPress("f5"); break;
                case "new_tab": inputInjector.KeyCombo(["ctrl", "t"]); break;
                case "close_tab": inputInjector.KeyCombo(["ctrl", "w"]); break;
                case "next_tab": inputInjector.KeyCombo(["ctrl", "tab"]); break;
            }
            return Task.CompletedTask;
        };
        runtime.OnPowerActionAsync = action =>
        {
            var res = action.ToLowerInvariant() switch
            {
                "lock" => powerManager.LockNow(),
                "suspend" => powerManager.SuspendNow(),
                "restart" => powerManager.ScheduleRestart("iPhone"),
                "shutdown" => powerManager.ScheduleShutdown("iPhone"),
                _ => (false, "Ação de energia inválida.")
            };
            return Task.FromResult(res);
        };

        runtime.OnPowerCancelAsync = () => Task.FromResult(powerManager.CancelPending("iPhone"));

        runtime.BuildExtendedState = () =>
        {
            var vol = volumeService.GetState();
            var cfg = configStore.Current;
            var pState = powerManager.CurrentState;
            var nowPlaying = mediaOrchestrator.GetCachedSummary();
            return new
            {
                type = "state",
                volume = vol.LevelPercent,
                muted = vol.IsMuted,
                elevatedWindow = inputInjector.IsForegroundWindowElevated(),
                shutdownPending = pState.IsPending,
                shutdownSecondsRemaining = pState.SecondsRemaining,
                shutdownAction = pState.Action == PowerCountdownAction.Restart ? "Reiniciando" : "Desligando",
                nowPlayingTitle = nowPlaying.Title,
                nowPlayingSource = nowPlaying.Source,
                adSkipAvailable = nowPlaying.AdSkipAvailable,
                apps = cfg.Apps.Select(a => new { id = a.Id, name = a.Name, icon = a.Icon }),
                macros = cfg.Macros.Select(m => new { id = m.Id, name = m.Name, icon = m.Icon })
            };
        };

        // Iniciar Kestrel em background e rodar o loop WinForms da bandeja no thread principal STA
        app.StartAsync().GetAwaiter().GetResult();

        var sinric = app.Services.GetRequiredService<SinricProClient>();
        _ = StartSinricIfConfiguredAsync(configStore, secretProtector, sinric);

        // Atualização periódica leve (5s) para manter VLC/SMTC no histórico de 4h e no "Tocando agora" do iPhone
        using var mediaPollCts = new CancellationTokenSource();
        _ = Task.Run(async () =>
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
            while (await timer.WaitForNextTickAsync(mediaPollCts.Token))
            {
                try
                {
                    var prev = mediaOrchestrator.GetCachedSummary();
                    var next = await mediaOrchestrator.RefreshSummaryAsync(mediaPollCts.Token);
                    if (prev != next)
                        await runtime.BroadcastStateAsync();
                }
                catch { }
            }
        });

        ApplicationConfiguration.Initialize();
        var uiSyncContext = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        SynchronizationContext.SetSynchronizationContext(uiSyncContext);
        ShutdownCountdownForm? shutdownForm = null;

        powerManager.StateChanged += state =>
        {
            _ = runtime.BroadcastStateAsync();
            uiSyncContext.Post(_ =>
            {
                if (state.IsPending)
                {
                    if (shutdownForm is null || shutdownForm.IsDisposed)
                    {
                        shutdownForm = new ShutdownCountdownForm(() => powerManager.CancelPending("Tela do PC"));
                        shutdownForm.Show();
                    }
                    shutdownForm.UpdateCountdown(state);
                    shutdownForm.BringToFront();
                }
                else if (shutdownForm is not null && !shutdownForm.IsDisposed)
                {
                    shutdownForm.Close();
                    shutdownForm.Dispose();
                    shutdownForm = null;
                }
            }, null);
        };
        var openPanel = (string hash) =>
        {
            var session = tokenService.CreatePanelSessionToken();
            var url = $"http://127.0.0.1:{localPort}/panel/?session={Uri.EscapeDataString(session)}{hash}";
            TrayApplicationContext.OpenUrlInBrowser(url);
        };

        EventWaitHandle? openPanelEvent = null;
        RegisteredWaitHandle? openPanelWaitHandle = null;
        try
        {
            openPanelEvent = new EventWaitHandle(false, EventResetMode.AutoReset, OpenPanelEventName);
            openPanelWaitHandle = ThreadPool.RegisterWaitForSingleObject(
                openPanelEvent,
                (_, timedOut) =>
                {
                    if (!timedOut)
                        uiSyncContext.Post(_ => openPanel(""), null);
                },
                null,
                Timeout.Infinite,
                executeOnlyOnce: false);
        }
        catch { }

        var shutdownExecuted = false;
        void ShutdownServices()
        {
            if (shutdownExecuted) return;
            shutdownExecuted = true;

            try { openPanelWaitHandle?.Unregister(null); } catch { }
            try { openPanelEvent?.Dispose(); } catch { }
            try { mediaPollCts.Cancel(); } catch { }

            // Roda fora da thread WinForms para nunca travar no SynchronizationContext da UI
            try
            {
                Task.Run(async () =>
                {
                    using var stopCts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    try { await sinric.StopAsync().WaitAsync(stopCts.Token).ConfigureAwait(false); } catch { }
                    try { await app.StopAsync(stopCts.Token).ConfigureAwait(false); } catch { }
                }).Wait(TimeSpan.FromSeconds(3));
            }
            catch { }

            try { powerManager.Dispose(); } catch { }
        }

        using var tray = new TrayApplicationContext(
            onOpenPanel: () => openPanel(""),
            onPairPhone: () =>
            {
                tokenService.GeneratePairingCode(forExtension: false);
                openPanel("#sec-pair");
            },
            onTogglePause: () => runtime.TogglePause(),
            onOpenLogs: () => TrayApplicationContext.OpenUrlInBrowser(LogsDir),
            onRestart: () =>
            {
                ShutdownServices();
                ReleaseSingleInstanceMutex();

                var exe = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exe))
                {
                    try { Process.Start(new ProcessStartInfo { FileName = exe, UseShellExecute = true }); } catch { }
                }
                Application.Exit();
            },
            onExit: () =>
            {
                ShutdownServices();
                ReleaseSingleInstanceMutex();
            });

        runtime.OnNotifyUser = (title, msg) => tray.ShowNotification(title, msg);
        mediaOrchestrator.OnNotifyAmbiguity = (title, msg) =>
        {
            tray.ShowNotification(title, msg, ToolTipIcon.Warning);
            _ = runtime.BroadcastToastAsync(msg);
        };

        if (openPanelOnStart)
            uiSyncContext.Post(_ => openPanel(""), null);

        Application.Run(tray);

        ShutdownServices();
        ReleaseSingleInstanceMutex();
        Environment.Exit(0);
    }

    private static async Task StartSinricIfConfiguredAsync(ConfigStore store, ISecretProtector protector, SinricProClient sinric)
    {
        var cfg = store.Current;
        var creds = new SinricCredentials(
            protector.Unprotect(cfg.SinricAppKeyProtected) ?? "",
            protector.Unprotect(cfg.SinricAppSecretProtected) ?? "",
            cfg.SinricDeviceId ?? "");
        if (creds.IsConfigured)
            await sinric.ConfigureAndStartAsync(creds);
    }

    private static void MapPhoneRoutes(
        WebApplication app,
        int phonePort,
        ConfigStore configStore,
        TokenService tokenService,
        AppRuntime runtime)
    {
        var phoneRoot = Path.Combine(AppContext.BaseDirectory, "wwwroot", "phone");

        app.MapGet("/", async (HttpContext ctx) =>
        {
            if (ctx.Connection.LocalPort != phonePort)
                return Results.NotFound();
            return await ServeStaticFileAsync(ctx, Path.Combine(phoneRoot, "index.html"), "text/html; charset=utf-8");
        });

        app.MapGet("/{file}", async (HttpContext ctx, string file) =>
        {
            if (ctx.Connection.LocalPort != phonePort)
                return Results.NotFound();

            var allowedFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["index.html"] = "text/html; charset=utf-8",
                ["app.css"] = "text/css; charset=utf-8",
                ["app.js"] = "application/javascript; charset=utf-8",
                ["sw.js"] = "application/javascript; charset=utf-8",
                ["manifest.webmanifest"] = "application/manifest+json; charset=utf-8",
                ["icon.svg"] = "image/svg+xml",
                ["icon-180.png"] = "image/png",
                ["icon-192.png"] = "image/png",
                ["icon-512.png"] = "image/png",
                ["favicon.ico"] = "image/x-icon"
            };

            if (!allowedFiles.TryGetValue(file, out var contentType))
                return Results.NotFound();

            return await ServeStaticFileAsync(ctx, Path.Combine(phoneRoot, file), contentType);
        });

        app.MapPost("/api/pair", async (HttpContext ctx) =>
        {
            if (ctx.Connection.LocalPort != phonePort)
                return Results.NotFound();

            JsonDocument doc;
            try { doc = await JsonDocument.ParseAsync(ctx.Request.Body); }
            catch (JsonException) { return Results.BadRequest(new { error = "JSON inválido." }); }
            using (doc)
            {
                var code = doc.RootElement.TryGetProperty("code", out var c) ? c.GetString() ?? "" : "";
                var name = doc.RootElement.TryGetProperty("deviceName", out var n) ? n.GetString() ?? "Meu Celular" : "Meu Celular";

                var result = tokenService.RedeemPhoneCode(code, name, configStore.Current);
                if (!result.Success)
                    return Results.BadRequest(new { error = result.Error });

                configStore.Save();
                return Results.Ok(new { token = result.PlainToken, deviceId = result.DeviceId });
            }
        });

        app.Map("/ws/phone", async (HttpContext ctx) =>
        {
            if (ctx.Connection.LocalPort != phonePort || !ctx.WebSockets.IsWebSocketRequest)
            {
                ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }
            await runtime.HandlePhoneWebSocketAsync(ctx, ctx.RequestAborted);
        });
    }

    private static void MapPanelRoutes(
        WebApplication app,
        int localPort,
        ConfigStore configStore,
        TokenService tokenService,
        ISecretProtector protector,
        AppRuntime runtime,
        ConnectionHeaderLog headerLog)
    {
        var panelRoot = Path.Combine(AppContext.BaseDirectory, "wwwroot", "panel");

        bool IsAdminAuthorized(HttpContext ctx)
        {
            if (ctx.Connection.LocalPort != localPort) return false;
            var session = ctx.Request.Headers["X-Panel-Session"].ToString();
            return tokenService.ValidatePanelSessionToken(session);
        }

        app.MapGet("/panel/", async (HttpContext ctx) =>
        {
            if (ctx.Connection.LocalPort != localPort) return Results.NotFound();
            return await ServeStaticFileAsync(ctx, Path.Combine(panelRoot, "index.html"), "text/html; charset=utf-8");
        });

        app.MapGet("/panel/{file}", async (HttpContext ctx, string file) =>
        {
            if (ctx.Connection.LocalPort != localPort) return Results.NotFound();
            var allowed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["index.html"] = "text/html; charset=utf-8",
                ["panel.css"] = "text/css; charset=utf-8",
                ["panel.js"] = "application/javascript; charset=utf-8",
                ["qrcode.js"] = "application/javascript; charset=utf-8",
                ["favicon.ico"] = "image/x-icon"
            };
            if (!allowed.TryGetValue(file, out var ct)) return Results.NotFound();
            return await ServeStaticFileAsync(ctx, Path.Combine(panelRoot, file), ct);
        });

        app.MapGet("/api/diag/headers", (HttpContext ctx) =>
        {
            if (!IsAdminAuthorized(ctx)) return Results.Unauthorized();
            return Results.Ok(headerLog.GetRecent());
        });

        app.MapGet("/api/admin/state", (HttpContext ctx, SinricProClient sinric, ExtensionHubService extHub) =>
        {
            if (!IsAdminAuthorized(ctx)) return Results.Unauthorized();
            var cfg = configStore.Current;
            var net = LocalNetworkHelper.QueryLocalNetwork();
            var activeHost = !string.IsNullOrWhiteSpace(cfg.LocalHostOverride)
                ? cfg.LocalHostOverride.Trim()
                : net.PrimaryIp;

            return Results.Ok(new
            {
                phonePort = runtime.PhonePort,
                localPort = runtime.LocalPort,
                paused = runtime.IsPaused,
                lanConnected = !string.IsNullOrWhiteSpace(activeHost),
                localHost = activeHost,
                localHostOverride = cfg.LocalHostOverride,
                availableLocalIps = net.AvailableIps,
                machineHostName = net.MachineHostName,
                sinricConnected = sinric.IsConnected,
                sinricStatus = sinric.StatusMessage,
                sinricDeviceId = cfg.SinricDeviceId,
                sinricCommands = sinric.GetRecentCommands(),
                extensionConnected = extHub.IsConnected,
                vlcPort = cfg.Vlc.HttpPort,
                localSkipIntroSeconds = cfg.LocalSkipIntroSeconds,
                adminControlEnabled = cfg.AdminControlEnabled,
                activePhoneCode = tokenService.GetActivePairingCode(false)?.Code,
                activeExtCode = tokenService.GetActivePairingCode(true)?.Code,
                devices = cfg.PairedDevices.Select(d => new { d.Id, d.Name, d.PairedAtUtc }),
                extensions = cfg.PairedExtensions.Select(e => new { e.Id, e.BrowserName, e.PairedAtUtc }),
                apps = cfg.Apps,
                macros = cfg.Macros
            });
        });

        app.MapPost("/api/admin/pair-code", async (HttpContext ctx) =>
        {
            if (!IsAdminAuthorized(ctx)) return Results.Unauthorized();
            using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
            var forExt = doc.RootElement.TryGetProperty("forExtension", out var fe) && fe.GetBoolean();
            var active = tokenService.GeneratePairingCode(forExt);
            return Results.Ok(new { code = active.Code, expiresAtUtc = active.ExpiresAtUtc });
        });

        app.MapDelete("/api/admin/devices/{id}", async (HttpContext ctx, string id) =>
        {
            if (!IsAdminAuthorized(ctx)) return Results.Unauthorized();
            tokenService.RevokePhoneDevice(id, configStore.Current);
            configStore.Save();
            await runtime.DisconnectDeviceAsync(id);
            return Results.Ok(new { ok = true });
        });

        app.MapDelete("/api/admin/extensions/{id}", async (HttpContext ctx, string id, ExtensionHubService extHubSvc) =>
        {
            if (!IsAdminAuthorized(ctx)) return Results.Unauthorized();
            tokenService.RevokeExtension(id, configStore.Current);
            configStore.Save();
            await extHubSvc.DisconnectExtensionAsync(id);
            return Results.Ok(new { ok = true });
        });

        app.MapPost("/api/admin/sinric", async (HttpContext ctx, SinricProClient sinric) =>
        {
            if (!IsAdminAuthorized(ctx)) return Results.Unauthorized();
            using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
            var appKey = doc.RootElement.TryGetProperty("appKey", out var k) ? k.GetString() : null;
            var appSecret = doc.RootElement.TryGetProperty("appSecret", out var s) ? s.GetString() : null;
            var deviceId = doc.RootElement.TryGetProperty("deviceId", out var d) ? d.GetString() : null;

            configStore.Update(c =>
            {
                if (!string.IsNullOrWhiteSpace(appKey)) c.SinricAppKeyProtected = protector.Protect(appKey.Trim());
                if (!string.IsNullOrWhiteSpace(appSecret)) c.SinricAppSecretProtected = protector.Protect(appSecret.Trim());
                if (deviceId is not null) c.SinricDeviceId = deviceId.Trim();
            });

            await StartSinricIfConfiguredAsync(configStore, protector, sinric);
            return Results.Ok(new { ok = true });
        });

        app.MapPost("/api/admin/vlc", async (HttpContext ctx) =>
        {
            if (!IsAdminAuthorized(ctx)) return Results.Unauthorized();
            using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
            var port = doc.RootElement.TryGetProperty("httpPort", out var p) && p.TryGetInt32(out var pv) ? pv : 8080;
            var pwd = doc.RootElement.TryGetProperty("password", out var pw) ? pw.GetString() : null;
            var skipSec = doc.RootElement.TryGetProperty("skipIntroSeconds", out var sk) && sk.TryGetInt32(out var sv) ? sv : 85;

            configStore.Update(c =>
            {
                c.Vlc.HttpPort = Math.Clamp(port, 1024, 65535);
                if (!string.IsNullOrWhiteSpace(pwd))
                    c.Vlc.PasswordProtected = protector.Protect(pwd.Trim());
                c.LocalSkipIntroSeconds = Math.Clamp(skipSec, 5, 300);
            });
            return Results.Ok(new { ok = true });
        });

        app.MapPost("/api/admin/vlc/test", async (HttpContext ctx, MediaOrchestrator media) =>
        {
            if (!IsAdminAuthorized(ctx)) return Results.Unauthorized();
            var res = await media.TestVlcConnectionAsync(ctx.RequestAborted);
            return Results.Ok(new { ok = res.Ok, message = res.Message });
        });

        app.MapPost("/api/admin/apps", async (HttpContext ctx) =>
        {
            if (!IsAdminAuthorized(ctx)) return Results.Unauthorized();
            using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
            var name = doc.RootElement.TryGetProperty("name", out var n) ? n.GetString()?.Trim() ?? "" : "";
            var kind = doc.RootElement.TryGetProperty("kind", out var k) ? k.GetString()?.Trim() ?? "url" : "url";
            var target = doc.RootElement.TryGetProperty("target", out var t) ? t.GetString()?.Trim() ?? "" : "";
            var icon = doc.RootElement.TryGetProperty("icon", out var ic) ? ic.GetString()?.Trim() ?? "🚀" : "🚀";

            if (string.IsNullOrWhiteSpace(name))
                return Results.BadRequest(new { error = "Informe um nome para o atalho." });

            var check = AppLauncherPolicy.ValidateShortcutDefinition(kind, target);
            if (!check.Valid || string.IsNullOrWhiteSpace(check.NormalizedTarget))
                return Results.BadRequest(new { error = check.Error });

            var item = new RegisteredAppShortcut
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = name[..Math.Min(name.Length, 40)],
                Kind = kind.ToLowerInvariant(),
                Target = check.NormalizedTarget,
                Icon = string.IsNullOrWhiteSpace(icon) ? "🚀" : icon[..Math.Min(icon.Length, 4)]
            };

            configStore.Update(c => c.Apps.Add(item));
            await runtime.BroadcastStateAsync();
            return Results.Ok(item);
        });

        app.MapDelete("/api/admin/apps/{id}", async (HttpContext ctx, string id) =>
        {
            if (!IsAdminAuthorized(ctx)) return Results.Unauthorized();
            configStore.Update(c => c.Apps.RemoveAll(a => string.Equals(a.Id, id, StringComparison.Ordinal)));
            await runtime.BroadcastStateAsync();
            return Results.Ok(new { ok = true });
        });

        app.MapPost("/api/admin/macros", async (HttpContext ctx) =>
        {
            if (!IsAdminAuthorized(ctx)) return Results.Unauthorized();
            using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
            var name = doc.RootElement.TryGetProperty("name", out var n) ? n.GetString()?.Trim() ?? "" : "";
            var icon = doc.RootElement.TryGetProperty("icon", out var ic) ? ic.GetString()?.Trim() ?? "⚡" : "⚡";

            if (string.IsNullOrWhiteSpace(name))
                return Results.BadRequest(new { error = "Informe um nome para a macro." });

            var steps = new List<MacroStep>();
            if (doc.RootElement.TryGetProperty("steps", out var stEl) && stEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var s in stEl.EnumerateArray().Take(MacroEngine.MaxStepsPerMacro))
                {
                    var type = s.TryGetProperty("type", out var tp) ? tp.GetString()?.Trim().ToLowerInvariant() ?? "key" : "key";
                    if (type is not ("key" or "combo" or "delay" or "app")) continue;
                    var val = s.TryGetProperty("value", out var vl) ? vl.GetString()?.Trim() ?? "" : "";
                    var delayMs = s.TryGetProperty("delayMs", out var dm) && dm.TryGetInt32(out var d) ? Math.Clamp(d, 0, MacroEngine.MaxStepDelayMs) : 0;
                    steps.Add(new MacroStep { Type = type, Value = val, DelayMs = delayMs });
                }
            }

            if (steps.Count == 0)
                return Results.BadRequest(new { error = "Adicione pelo menos um passo válido na macro." });

            var macro = new MacroDefinition
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = name[..Math.Min(name.Length, 40)],
                Icon = string.IsNullOrWhiteSpace(icon) ? "⚡" : icon[..Math.Min(icon.Length, 4)],
                Steps = steps
            };

            configStore.Update(c => c.Macros.Add(macro));
            await runtime.BroadcastStateAsync();
            return Results.Ok(macro);
        });

        app.MapDelete("/api/admin/macros/{id}", async (HttpContext ctx, string id) =>
        {
            if (!IsAdminAuthorized(ctx)) return Results.Unauthorized();
            configStore.Update(c => c.Macros.RemoveAll(m => string.Equals(m.Id, id, StringComparison.Ordinal)));
            await runtime.BroadcastStateAsync();
            return Results.Ok(new { ok = true });
        });

        app.MapPost("/api/admin/security", async (HttpContext ctx) =>
        {
            if (!IsAdminAuthorized(ctx)) return Results.Unauthorized();
            using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
            var localHostOverride = doc.RootElement.TryGetProperty("localHostOverride", out var h) ? h.GetString() : null;

            configStore.Update(c =>
            {
                c.LocalHostOverride = string.IsNullOrWhiteSpace(localHostOverride) ? null : localHostOverride.Trim();
            });

            return Results.Ok(new { ok = true });
        });

        app.MapPost("/api/admin/elevation-toggle", (HttpContext ctx) =>
        {
            if (!IsAdminAuthorized(ctx)) return Results.Unauthorized();
            var nextEnable = !configStore.Current.AdminControlEnabled;
            var exePath = Environment.ProcessPath ?? "";
            var res = AdminElevationHelper.SetAdminStartupTask(nextEnable, exePath);
            if (res.Ok)
            {
                configStore.Update(c => c.AdminControlEnabled = nextEnable);
            }
            return Results.Ok(new { ok = res.Ok, enabled = configStore.Current.AdminControlEnabled, message = res.Message });
        });
    }

    private static void MapExtensionRoutes(
        WebApplication app,
        int localPort,
        ConfigStore configStore,
        TokenService tokenService)
    {
        app.MapPost("/api/extension/pair", async (HttpContext ctx) =>
        {
            if (ctx.Connection.LocalPort != localPort)
                return Results.NotFound();

            var originCheck = OriginHostValidator.ValidateExtensionWebSocket(
                ctx.Request.Headers.Host.ToString(),
                ctx.Request.Headers.Origin.ToString(),
                configStore.Current.ExtensionFixedId);
            if (!originCheck.Allowed)
                return Results.Json(new { error = originCheck.Reason }, statusCode: StatusCodes.Status403Forbidden);

            using var doc = await JsonDocument.ParseAsync(ctx.Request.Body);
            var code = doc.RootElement.TryGetProperty("code", out var c) ? c.GetString() ?? "" : "";
            var browser = doc.RootElement.TryGetProperty("browserName", out var b) ? b.GetString() ?? "Brave" : "Brave";

            var res = tokenService.RedeemExtensionCode(code, browser, configStore.Current);
            if (!res.Success)
                return Results.BadRequest(new { error = res.Error });

            configStore.Save();
            return Results.Ok(new { token = res.PlainToken, id = res.DeviceId });
        });

        app.Map("/ws/extension", async (HttpContext ctx, ExtensionHubService extHub) =>
        {
            if (ctx.Connection.LocalPort != localPort || !ctx.WebSockets.IsWebSocketRequest)
            {
                ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }
            await extHub.HandleWebSocketAsync(ctx, ctx.RequestAborted);
        });
    }

    private static async Task<IResult> ServeStaticFileAsync(HttpContext ctx, string fullPath, string contentType)
    {
        if (!File.Exists(fullPath))
            return Results.NotFound();
        ctx.Response.ContentType = contentType;
        ctx.Response.Headers.CacheControl = "no-cache";
        await ctx.Response.SendFileAsync(fullPath);
        return Results.Empty;
    }
}
