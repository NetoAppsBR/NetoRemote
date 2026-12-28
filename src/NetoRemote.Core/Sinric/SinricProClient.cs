using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using Microsoft.Extensions.Logging;

namespace NetoRemote.Core.Sinric;

public sealed record SinricExecutionResponse(bool Success, string Message, object? ResponseValue = null);

/// <summary>
/// Cliente WebSocket mínimo e resiliente para Sinric Pro (wss://ws.sinric.pro).
/// Não envia eventos espontâneos de estado/volume para respeitar os limites do Sinric.
/// </summary>
public sealed class SinricProClient : IAsyncDisposable
{
    private static readonly Uri DefaultEndpoint = new("wss://ws.sinric.pro");

    private readonly ILogger<SinricProClient> _logger;
    private readonly SinricProtocol _protocol = new();
    private readonly ConcurrentQueue<SinricCommandLogEntry> _recentCommands = new();
    private readonly Func<SinricMappedCommand, CancellationToken, Task<SinricExecutionResponse>> _commandHandler;
    private readonly Uri _endpoint;

    private CancellationTokenSource? _loopCts;
    private Task? _loopTask;
    private volatile bool _isConnected;
    private string _statusMessage = "Não configurado";
    private SinricCredentials? _currentCredentials;

    public SinricProClient(
        ILogger<SinricProClient> logger,
        Func<SinricMappedCommand, CancellationToken, Task<SinricExecutionResponse>> commandHandler,
        Uri? endpoint = null)
    {
        _logger = logger;
        _commandHandler = commandHandler;
        _endpoint = endpoint ?? DefaultEndpoint;
    }

    public bool IsConnected => _isConnected;
    public string StatusMessage => _statusMessage;
    public IReadOnlyList<SinricCommandLogEntry> GetRecentCommands() => _recentCommands.ToArray();

    public async Task ConfigureAndStartAsync(SinricCredentials? credentials, CancellationToken cancellationToken = default)
    {
        await StopAsync();
        _currentCredentials = credentials;

        if (credentials is null || !credentials.IsConfigured)
        {
            _statusMessage = "Não configurado";
            return;
        }

        _loopCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _statusMessage = "Conectando ao Sinric Pro...";
        _loopTask = Task.Run(() => RunConnectionLoopAsync(credentials, _loopCts.Token));
    }

    public async Task StopAsync()
    {
        if (_loopCts is not null)
        {
            try { await _loopCts.CancelAsync().ConfigureAwait(false); } catch { }
            if (_loopTask is not null)
            {
                try { await _loopTask.ConfigureAwait(false); } catch { }
            }
            _loopCts.Dispose();
            _loopCts = null;
            _loopTask = null;
        }

        _isConnected = false;
    }

    private async Task RunConnectionLoopAsync(SinricCredentials creds, CancellationToken ct)
    {
        var backoffSeconds = 2;

        while (!ct.IsCancellationRequested)
        {
            using var ws = new ClientWebSocket();
            ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(25);
            ws.Options.SetRequestHeader("appkey", creds.AppKey.Trim());
            ws.Options.SetRequestHeader("deviceids", creds.DeviceId.Trim());
            ws.Options.SetRequestHeader("platform", "NetoRemote");
            ws.Options.SetRequestHeader("sdkversion", "1.0.0");
            ws.Options.SetRequestHeader("restoredevicestates", "false");

            try
            {
                _statusMessage = "Conectando ao Sinric Pro...";
                await ws.ConnectAsync(_endpoint, ct);
                _isConnected = true;
                _statusMessage = "Conectado ao Sinric Pro";
                backoffSeconds = 2;
                _logger.LogInformation("Sinric Pro conectado para o dispositivo configurado.");

                await ReceiveLoopAsync(ws, creds, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _isConnected = false;
                _statusMessage = $"Desconectado ({ex.Message})";
                _logger.LogWarning("Conexão Sinric Pro interrompida: {Message}. Tentando novamente em {Seconds}s.", ex.Message, backoffSeconds);
            }
            finally
            {
                _isConnected = false;
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(backoffSeconds), ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            backoffSeconds = Math.Min(backoffSeconds * 2, 60);
        }
    }

    private async Task ReceiveLoopAsync(ClientWebSocket ws, SinricCredentials creds, CancellationToken ct)
    {
        var buffer = new byte[8192];
        using var ms = new MemoryStream();

        while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
        {
            ms.SetLength(0);
            WebSocketReceiveResult result;
            do
            {
                result = await ws.ReceiveAsync(buffer, ct);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Fechado", ct);
                    return;
                }

                if (result.MessageType == WebSocketMessageType.Text)
                {
                    ms.Write(buffer, 0, result.Count);
                    if (ms.Length > 65536)
                    {
                        _logger.LogWarning("Mensagem Sinric excedeu 64 KB; ignorada.");
                        return;
                    }
                }
            } while (!result.EndOfMessage);

            var rawText = Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
            if (string.IsNullOrWhiteSpace(rawText))
                continue;

            if (_protocol.TryHandleTimestampMessage(rawText))
            {
                _logger.LogInformation("Sinric Pro sincronizou relógio do servidor (desvio: {Offset}s).", _protocol.ServerClockOffsetSeconds);
                continue;
            }

            var verification = _protocol.VerifyAndParseRequest(rawText, creds.DeviceId.Trim(), creds.AppSecret.Trim());
            if (!verification.IsValid || verification.Command is null)
            {
                _logger.LogWarning("Comando Sinric rejeitado. Action={Action}, Motivo={Reason}", verification.RawAction ?? "?", verification.RejectionReason);
                RecordLog(new SinricCommandLogEntry(
                    DateTimeOffset.UtcNow,
                    false,
                    verification.RawAction ?? "desconhecido",
                    "Rejeitado",
                    verification.RawDeviceId,
                    verification.RejectionReason));
                continue;
            }

            var cmd = verification.Command;
            _logger.LogInformation("Comando Sinric recebido e verificado: Action={RawAction}, Control={Control}, Mapeado={Kind}",
                cmd.RawAction, cmd.RawControl ?? "-", cmd.Kind);

            SinricExecutionResponse execResponse;
            try
            {
                execResponse = await _commandHandler(cmd, ct);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao executar comando Sinric {Kind}", cmd.Kind);
                execResponse = new SinricExecutionResponse(false, "Erro interno ao executar comando");
            }

            RecordLog(new SinricCommandLogEntry(
                DateTimeOffset.UtcNow,
                execResponse.Success,
                string.IsNullOrEmpty(cmd.RawControl) ? cmd.RawAction : $"{cmd.RawAction}:{cmd.RawControl}",
                cmd.Kind.ToString(),
                cmd.DeviceId,
                execResponse.Message));

            var responseJson = _protocol.BuildSignedResponseJson(
                cmd,
                execResponse.Success,
                execResponse.Message,
                execResponse.ResponseValue,
                creds.AppSecret.Trim());

            var responseBytes = Encoding.UTF8.GetBytes(responseJson);
            await ws.SendAsync(responseBytes, WebSocketMessageType.Text, true, ct);
        }
    }

    private void RecordLog(SinricCommandLogEntry entry)
    {
        _recentCommands.Enqueue(entry);
        while (_recentCommands.Count > 100 && _recentCommands.TryDequeue(out _))
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
    }
}
