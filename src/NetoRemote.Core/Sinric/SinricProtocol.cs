using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace NetoRemote.Core.Sinric;

/// <summary>
/// Implementação enxuta e auditável do protocolo Sinric Pro v2 (WebSocket + HMAC-SHA256 Base64).
/// Valida assinatura em tempo constante sobre o JSON bruto do payload, rejeita mensagens antigas
/// ou repetidas (replay), restringe estritamente ao Device ID configurado e separa energia de mídia.
/// </summary>
public sealed class SinricProtocol
{
    private readonly TimeSpan _maxMessageAge;
    private readonly ConcurrentDictionary<string, DateTimeOffset> _seenReplyTokens = new();
    private long _serverClockOffsetSeconds;

    public SinricProtocol(TimeSpan? maxMessageAge = null)
    {
        _maxMessageAge = maxMessageAge ?? TimeSpan.FromSeconds(60);
    }

    public long ServerClockOffsetSeconds => Interlocked.Read(ref _serverClockOffsetSeconds);

    public void UpdateServerClock(long serverUnixSeconds, DateTimeOffset? localNowUtc = null)
    {
        var now = (localNowUtc ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
        Interlocked.Exchange(ref _serverClockOffsetSeconds, serverUnixSeconds - now);
    }

    public long GetAdjustedUnixTimeSeconds(DateTimeOffset? localNowUtc = null)
    {
        var now = (localNowUtc ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
        return now + ServerClockOffsetSeconds;
    }

    public static string ComputeHmacBase64(string rawPayloadJson, string appSecret)
    {
        ArgumentNullException.ThrowIfNull(rawPayloadJson);
        ArgumentNullException.ThrowIfNull(appSecret);

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(appSecret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(rawPayloadJson));
        return Convert.ToBase64String(hash);
    }

    public static bool VerifyHmac(string rawPayloadJson, string providedHmacBase64, string appSecret)
    {
        if (string.IsNullOrWhiteSpace(providedHmacBase64) || string.IsNullOrWhiteSpace(appSecret))
            return false;

        try
        {
            var expectedBytes = Convert.FromBase64String(ComputeHmacBase64(rawPayloadJson, appSecret));
            var providedBytes = Convert.FromBase64String(providedHmacBase64.Trim());
            return expectedBytes.Length == providedBytes.Length &&
                   CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>
    /// Tenta extrair o timestamp inicial de sincronização enviado pelo servidor Sinric Pro:
    /// {"timestamp": 1700000000}
    /// </summary>
    public bool TryHandleTimestampMessage(string rawJson, DateTimeOffset? nowUtc = null)
    {
        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty("timestamp", out var tsProp) &&
                tsProp.TryGetInt64(out var ts) &&
                !doc.RootElement.TryGetProperty("payload", out _))
            {
                UpdateServerClock(ts, nowUtc);
                return true;
            }
        }
        catch (JsonException)
        {
        }

        return false;
    }

    public SinricVerificationResult VerifyAndParseRequest(
        string rawJson,
        string expectedDeviceId,
        string appSecret,
        DateTimeOffset? nowUtc = null)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
            return new SinricVerificationResult(false, "Mensagem vazia", null, null, null);

        if (string.IsNullOrWhiteSpace(expectedDeviceId) || string.IsNullOrWhiteSpace(appSecret))
            return new SinricVerificationResult(false, "Credenciais Sinric não configuradas", null, null, null);

        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return new SinricVerificationResult(false, "JSON raiz inválido", null, null, null);

            if (!root.TryGetProperty("payload", out var payloadEl) || payloadEl.ValueKind != JsonValueKind.Object)
                return new SinricVerificationResult(false, "Campo payload ausente", null, null, null);

            if (!root.TryGetProperty("signature", out var sigEl) ||
                sigEl.ValueKind != JsonValueKind.Object ||
                !sigEl.TryGetProperty("HMAC", out var hmacEl) ||
                hmacEl.ValueKind != JsonValueKind.String)
            {
                return new SinricVerificationResult(false, "Assinatura HMAC ausente", null, null, null);
            }

            var rawPayloadText = payloadEl.GetRawText();
            var providedHmac = hmacEl.GetString() ?? string.Empty;

            if (!VerifyHmac(rawPayloadText, providedHmac, appSecret))
            {
                var actionForLog = payloadEl.TryGetProperty("action", out var a) ? a.GetString() : null;
                var devForLog = payloadEl.TryGetProperty("deviceId", out var d) ? d.GetString() : null;
                return new SinricVerificationResult(false, "Assinatura HMAC inválida", null, actionForLog, devForLog);
            }

            var msgType = payloadEl.TryGetProperty("type", out var typeEl) ? typeEl.GetString() : null;
            if (!string.Equals(msgType, "request", StringComparison.OrdinalIgnoreCase))
                return new SinricVerificationResult(false, $"Tipo de mensagem ignorado: {msgType}", null, null, null);

            var deviceId = payloadEl.TryGetProperty("deviceId", out var deviceEl) ? deviceEl.GetString() : null;
            var action = payloadEl.TryGetProperty("action", out var actionEl) ? actionEl.GetString() : null;

            if (!string.Equals(deviceId, expectedDeviceId, StringComparison.Ordinal))
                return new SinricVerificationResult(false, "Device ID diferente do configurado (ignorado para não afetar outros projetos)", null, action, deviceId);

            if (!payloadEl.TryGetProperty("createdAt", out var createdEl) || !createdEl.TryGetInt64(out var createdAt))
                return new SinricVerificationResult(false, "Campo createdAt ausente ou inválido", null, action, deviceId);

            var now = nowUtc ?? DateTimeOffset.UtcNow;
            var adjustedNowSec = GetAdjustedUnixTimeSeconds(now);
            var deltaSeconds = Math.Abs(adjustedNowSec - createdAt);
            if (deltaSeconds > _maxMessageAge.TotalSeconds)
                return new SinricVerificationResult(false, $"Mensagem expirada ou fora da janela de tempo ({deltaSeconds}s)", null, action, deviceId);

            var replyToken = payloadEl.TryGetProperty("replyToken", out var rtEl) ? rtEl.GetString() : null;
            if (string.IsNullOrWhiteSpace(replyToken))
                return new SinricVerificationResult(false, "Campo replyToken ausente", null, action, deviceId);

            PruneExpiredTokens(now);
            if (!_seenReplyTokens.TryAdd(replyToken, now))
                return new SinricVerificationResult(false, "Mensagem repetida (replyToken já processado)", null, action, deviceId);

            if (string.IsNullOrWhiteSpace(action))
                return new SinricVerificationResult(false, "Campo action ausente", null, null, deviceId);

            var valueEl = payloadEl.TryGetProperty("value", out var v) ? v.Clone() : default;
            var mapped = MapCommand(action, valueEl, deviceId!, replyToken, createdAt);
            return new SinricVerificationResult(true, null, mapped, action, deviceId);
        }
        catch (JsonException ex)
        {
            return new SinricVerificationResult(false, $"JSON malformado: {ex.Message}", null, null, null);
        }
    }

    public static SinricMappedCommand MapCommand(
        string action,
        JsonElement value,
        string deviceId,
        string replyToken,
        long createdAt)
    {
        var normalizedAction = action.Trim();

        if (normalizedAction.Equals("setPowerState", StringComparison.OrdinalIgnoreCase))
        {
            var state = TryGetString(value, "state");
            var kind = state?.Trim().ToLowerInvariant() switch
            {
                "off" => SinricActionKind.PowerOff,
                "on" => SinricActionKind.PowerOn,
                _ => SinricActionKind.Unknown
            };
            return new SinricMappedCommand(kind, normalizedAction, state, null, null, null, deviceId, replyToken, createdAt, value);
        }

        if (normalizedAction.Equals("mediaControl", StringComparison.OrdinalIgnoreCase))
        {
            var control = TryGetString(value, "control");
            var kind = control?.Trim().ToLowerInvariant() switch
            {
                "play" => SinricActionKind.MediaPlay,
                "pause" => SinricActionKind.MediaPause,
                "stop" => SinricActionKind.MediaStop,
                "next" => SinricActionKind.MediaNext,
                "previous" => SinricActionKind.MediaPrevious,
                "fastforward" => SinricActionKind.MediaFastForward,
                "rewind" => SinricActionKind.MediaRewind,
                "startover" => SinricActionKind.MediaStartOver,
                _ => SinricActionKind.Unknown
            };
            // Garantia explícita: mediaControl NUNCA produz ação de energia.
            return new SinricMappedCommand(kind, normalizedAction, control, null, null, null, deviceId, replyToken, createdAt, value);
        }

        if (normalizedAction.Equals("setVolume", StringComparison.OrdinalIgnoreCase))
        {
            var vol = TryGetInt(value, "volume");
            return new SinricMappedCommand(
                vol.HasValue ? SinricActionKind.VolumeSet : SinricActionKind.Unknown,
                normalizedAction, null, vol, null, null, deviceId, replyToken, createdAt, value);
        }

        if (normalizedAction.Equals("adjustVolume", StringComparison.OrdinalIgnoreCase))
        {
            var delta = TryGetInt(value, "volume");
            return new SinricMappedCommand(
                delta.HasValue ? SinricActionKind.VolumeAdjust : SinricActionKind.Unknown,
                normalizedAction, null, null, delta, null, deviceId, replyToken, createdAt, value);
        }

        if (normalizedAction.Equals("setMute", StringComparison.OrdinalIgnoreCase))
        {
            var mute = TryGetBool(value, "mute");
            return new SinricMappedCommand(
                mute.HasValue ? SinricActionKind.VolumeMute : SinricActionKind.Unknown,
                normalizedAction, null, null, null, mute, deviceId, replyToken, createdAt, value);
        }

        return new SinricMappedCommand(SinricActionKind.Unknown, normalizedAction, null, null, null, null, deviceId, replyToken, createdAt, value);
    }

    public string BuildSignedResponseJson(
        SinricMappedCommand request,
        bool success,
        string message,
        object? responseValue,
        string appSecret,
        DateTimeOffset? nowUtc = null)
    {
        var createdAt = GetAdjustedUnixTimeSeconds(nowUtc);
        var payloadObj = new Dictionary<string, object?>
        {
            ["action"] = request.RawAction,
            ["clientId"] = "NetoRemote",
            ["createdAt"] = createdAt,
            ["deviceId"] = request.DeviceId,
            ["message"] = string.IsNullOrWhiteSpace(message) ? (success ? "OK" : "Error") : message,
            ["replyToken"] = request.ReplyToken,
            ["success"] = success,
            ["type"] = "response",
            ["value"] = responseValue ?? (request.RawValue.ValueKind != JsonValueKind.Undefined ? request.RawValue : new { })
        };

        var payloadJson = JsonSerializer.Serialize(payloadObj);
        var hmac = ComputeHmacBase64(payloadJson, appSecret);

        // Construímos o envelope com o JSON exato do payload já assinado, evitando divergência na serialização.
        return $"{{\"header\":{{\"payloadVersion\":2,\"signatureVersion\":1}},\"payload\":{payloadJson},\"signature\":{{\"HMAC\":{JsonSerializer.Serialize(hmac)}}}}}";
    }

    private void PruneExpiredTokens(DateTimeOffset now)
    {
        var retentionSeconds = Math.Max(300.0, _maxMessageAge.TotalSeconds * 2.0);
        var cutoff = now - TimeSpan.FromSeconds(retentionSeconds);
        foreach (var kvp in _seenReplyTokens)
        {
            if (kvp.Value < cutoff)
                _seenReplyTokens.TryRemove(kvp.Key, out _);
        }
    }

    private static string? TryGetString(JsonElement el, string prop)
    {
        if (el.ValueKind == JsonValueKind.Object && el.TryGetProperty(prop, out var p) && p.ValueKind == JsonValueKind.String)
            return p.GetString();
        return null;
    }

    private static int? TryGetInt(JsonElement el, string prop)
    {
        if (el.ValueKind == JsonValueKind.Object && el.TryGetProperty(prop, out var p))
        {
            if (p.ValueKind == JsonValueKind.Number && p.TryGetInt32(out var i)) return i;
            if (p.ValueKind == JsonValueKind.String && int.TryParse(p.GetString(), out var parsed)) return parsed;
        }
        return null;
    }

    private static bool? TryGetBool(JsonElement el, string prop)
    {
        if (el.ValueKind == JsonValueKind.Object && el.TryGetProperty(prop, out var p))
        {
            if (p.ValueKind == JsonValueKind.True) return true;
            if (p.ValueKind == JsonValueKind.False) return false;
        }
        return null;
    }
}
