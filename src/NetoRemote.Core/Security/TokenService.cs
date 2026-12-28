using System.Security.Cryptography;
using System.Text;
using NetoRemote.Core.Config;

namespace NetoRemote.Core.Security;

public sealed record ActivePairingCode(string Code, DateTimeOffset ExpiresAtUtc, int RemainingAttempts, bool IsExtension);

public sealed record PairingExchangeResult(bool Success, string? Error, string? PlainToken, string? DeviceId);

/// <summary>
/// Gerencia códigos de pareamento de 6 dígitos (uso único, 5 min, limite de tentativas),
/// tokens aleatórios por aparelho/extensão (armazenando apenas o hash SHA-256) e
/// tokens de sessão do painel local abertos pela bandeja.
/// </summary>
public sealed class TokenService
{
    private readonly object _lock = new();
    private readonly int _maxAttempts;
    private readonly TimeSpan _codeLifetime;
    private readonly Func<DateTimeOffset> _clock;

    private string? _phoneCode;
    private DateTimeOffset _phoneCodeExpiresUtc;
    private int _phoneAttemptsRemaining;

    private string? _extCode;
    private DateTimeOffset _extCodeExpiresUtc;
    private int _extAttemptsRemaining;

    private readonly HashSet<string> _panelSessionTokenHashes = new(StringComparer.Ordinal);

    public TokenService(
        int maxAttempts = 5,
        TimeSpan? codeLifetime = null,
        Func<DateTimeOffset>? clock = null)
    {
        _maxAttempts = Math.Max(1, maxAttempts);
        _codeLifetime = codeLifetime ?? TimeSpan.FromMinutes(5);
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    public static string GenerateSecureToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    public static string HashTokenHex(string plainToken)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(plainToken));
        return Convert.ToHexString(hash);
    }

    public static bool VerifyTokenHash(string plainToken, string expectedHashHex)
    {
        if (string.IsNullOrWhiteSpace(plainToken) || string.IsNullOrWhiteSpace(expectedHashHex))
            return false;
        try
        {
            var actual = SHA256.HashData(Encoding.UTF8.GetBytes(plainToken));
            var expected = Convert.FromHexString(expectedHashHex);
            return actual.Length == expected.Length &&
                   CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public ActivePairingCode GeneratePairingCode(bool forExtension = false)
    {
        var num = RandomNumberGenerator.GetInt32(0, 1_000_000);
        var code = num.ToString("D6");
        var expires = _clock().Add(_codeLifetime);

        lock (_lock)
        {
            if (forExtension)
            {
                _extCode = code;
                _extCodeExpiresUtc = expires;
                _extAttemptsRemaining = _maxAttempts;
            }
            else
            {
                _phoneCode = code;
                _phoneCodeExpiresUtc = expires;
                _phoneAttemptsRemaining = _maxAttempts;
            }
        }

        return new ActivePairingCode(code, expires, _maxAttempts, forExtension);
    }

    public ActivePairingCode? GetActivePairingCode(bool forExtension = false)
    {
        var now = _clock();
        lock (_lock)
        {
            var code = forExtension ? _extCode : _phoneCode;
            var exp = forExtension ? _extCodeExpiresUtc : _phoneCodeExpiresUtc;
            var rem = forExtension ? _extAttemptsRemaining : _phoneAttemptsRemaining;
            if (code is null || now >= exp || rem <= 0)
                return null;
            return new ActivePairingCode(code, exp, rem, forExtension);
        }
    }

    public PairingExchangeResult RedeemPhoneCode(string submittedCode, string deviceName, string? tailscaleUser, AppConfig config)
    {
        var check = ConsumeCode(submittedCode, forExtension: false);
        if (!check.Valid)
            return new PairingExchangeResult(false, check.Error, null, null);

        var plainToken = GenerateSecureToken();
        var record = new PairedDeviceRecord
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = string.IsNullOrWhiteSpace(deviceName) ? "iPhone" : deviceName.Trim()[..Math.Min(deviceName.Trim().Length, 40)],
            TokenHashHex = HashTokenHex(plainToken),
            PairedAtUtc = _clock(),
            LastSeenUtc = _clock(),
            TailscaleUser = string.IsNullOrWhiteSpace(tailscaleUser) ? null : tailscaleUser.Trim()
        };

        lock (_lock)
        {
            config.PairedDevices.Add(record);
        }

        return new PairingExchangeResult(true, null, plainToken, record.Id);
    }

    public PairingExchangeResult RedeemExtensionCode(string submittedCode, string browserName, AppConfig config)
    {
        var check = ConsumeCode(submittedCode, forExtension: true);
        if (!check.Valid)
            return new PairingExchangeResult(false, check.Error, null, null);

        var plainToken = GenerateSecureToken();
        var record = new PairedExtensionRecord
        {
            Id = Guid.NewGuid().ToString("N"),
            BrowserName = string.IsNullOrWhiteSpace(browserName) ? "Brave" : browserName.Trim()[..Math.Min(browserName.Trim().Length, 32)],
            TokenHashHex = HashTokenHex(plainToken),
            PairedAtUtc = _clock()
        };

        lock (_lock)
        {
            config.PairedExtensions.Add(record);
        }

        return new PairingExchangeResult(true, null, plainToken, record.Id);
    }

    public PairedDeviceRecord? ValidatePhoneToken(string? plainToken, AppConfig config)
    {
        if (string.IsNullOrWhiteSpace(plainToken))
            return null;

        lock (_lock)
        {
            foreach (var dev in config.PairedDevices)
            {
                if (VerifyTokenHash(plainToken, dev.TokenHashHex))
                {
                    dev.LastSeenUtc = _clock();
                    return dev;
                }
            }
        }

        return null;
    }

    public PairedExtensionRecord? ValidateExtensionToken(string? plainToken, AppConfig config)
    {
        if (string.IsNullOrWhiteSpace(plainToken))
            return null;

        lock (_lock)
        {
            foreach (var ext in config.PairedExtensions)
            {
                if (VerifyTokenHash(plainToken, ext.TokenHashHex))
                    return ext;
            }
        }

        return null;
    }

    public bool RevokePhoneDevice(string deviceId, AppConfig config)
    {
        lock (_lock)
        {
            return config.PairedDevices.RemoveAll(d => string.Equals(d.Id, deviceId, StringComparison.Ordinal)) > 0;
        }
    }

    public bool RevokeExtension(string extId, AppConfig config)
    {
        lock (_lock)
        {
            return config.PairedExtensions.RemoveAll(e => string.Equals(e.Id, extId, StringComparison.Ordinal)) > 0;
        }
    }

    public string CreatePanelSessionToken()
    {
        var token = GenerateSecureToken();
        lock (_lock)
        {
            _panelSessionTokenHashes.Add(HashTokenHex(token));
        }
        return token;
    }

    public bool ValidatePanelSessionToken(string? plainToken)
    {
        if (string.IsNullOrWhiteSpace(plainToken))
            return false;

        lock (_lock)
        {
            foreach (var hash in _panelSessionTokenHashes)
            {
                if (VerifyTokenHash(plainToken, hash))
                    return true;
            }
        }

        return false;
    }

    private (bool Valid, string? Error) ConsumeCode(string submittedCode, bool forExtension)
    {
        var normalized = (submittedCode ?? string.Empty).Trim();
        var now = _clock();

        lock (_lock)
        {
            ref var code = ref (forExtension ? ref _extCode : ref _phoneCode);
            ref var exp = ref (forExtension ? ref _extCodeExpiresUtc : ref _phoneCodeExpiresUtc);
            ref var rem = ref (forExtension ? ref _extAttemptsRemaining : ref _phoneAttemptsRemaining);

            if (code is null)
                return (false, "Nenhum código de pareamento ativo. Gere um novo no painel do PC.");

            if (now >= exp)
            {
                code = null;
                rem = 0;
                return (false, "Código expirado. Gere um novo código no painel do PC.");
            }

            if (rem <= 0)
            {
                code = null;
                return (false, "Limite de tentativas excedido. Gere um novo código no painel do PC.");
            }

            var expectedBytes = Encoding.UTF8.GetBytes(code);
            var providedBytes = Encoding.UTF8.GetBytes(normalized);
            var matches = expectedBytes.Length == providedBytes.Length &&
                          CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);

            if (!matches)
            {
                rem--;
                if (rem <= 0)
                {
                    code = null;
                    return (false, "Código incorreto e limite de tentativas atingido. Gere um novo código.");
                }
                return (false, $"Código incorreto. Tentativas restantes: {rem}.");
            }

            // Uso único: invalida imediatamente após sucesso
            code = null;
            rem = 0;
            return (true, null);
        }
    }
}
