using System.Net;
using System.Text.Json;
using NetoRemote.Core.Config;
using NetoRemote.Core.Security;
using Xunit;

namespace NetoRemote.Tests;

public sealed class SecurityAndPairingTests
{
    [Fact]
    public void Pairing_ValidCode_ReturnsToken_StoresOnlyHash_AndIsOneTimeUse()
    {
        var now = DateTimeOffset.UtcNow;
        var service = new TokenService(maxAttempts: 5, codeLifetime: TimeSpan.FromMinutes(5), clock: () => now);
        var config = new AppConfig();

        var active = service.GeneratePairingCode(forExtension: false);
        Assert.Equal(6, active.Code.Length);

        var first = service.RedeemPhoneCode(active.Code, "Meu Celular", config);
        Assert.True(first.Success);
        Assert.False(string.IsNullOrWhiteSpace(first.PlainToken));

        // Guarda apenas o hash, nunca o token puro
        Assert.Single(config.PairedDevices);
        Assert.NotEqual(first.PlainToken, config.PairedDevices[0].TokenHashHex);
        Assert.NotNull(service.ValidatePhoneToken(first.PlainToken, config));

        // Uso único: segunda tentativa com o mesmo código falha
        var second = service.RedeemPhoneCode(active.Code, "Outro", config);
        Assert.False(second.Success);
    }

    [Fact]
    public void Pairing_ExpiredCode_IsRejected()
    {
        var now = DateTimeOffset.UtcNow;
        var service = new TokenService(codeLifetime: TimeSpan.FromMinutes(5), clock: () => now);
        var config = new AppConfig();
        var active = service.GeneratePairingCode();

        now = now.AddMinutes(6);
        var res = service.RedeemPhoneCode(active.Code, "iPhone", config);

        Assert.False(res.Success);
        Assert.Contains("expirado", res.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Pairing_TooManyWrongAttempts_LocksOutCode()
    {
        var service = new TokenService(maxAttempts: 3);
        var config = new AppConfig();
        var active = service.GeneratePairingCode();
        var wrong = active.Code == "000000" ? "111111" : "000000";

        Assert.False(service.RedeemPhoneCode(wrong, "A", config).Success);
        Assert.False(service.RedeemPhoneCode(wrong, "A", config).Success);
        Assert.False(service.RedeemPhoneCode(wrong, "A", config).Success);

        // Mesmo o código correto agora deve ser rejeitado
        var fourth = service.RedeemPhoneCode(active.Code, "A", config);
        Assert.False(fourth.Success);
    }

    [Fact]
    public void RevokeDevice_InvalidatesPreviouslyValidToken()
    {
        var service = new TokenService();
        var config = new AppConfig();
        var active = service.GeneratePairingCode();
        var paired = service.RedeemPhoneCode(active.Code, "iPhone", config);

        Assert.NotNull(service.ValidatePhoneToken(paired.PlainToken, config));
        Assert.True(service.RevokePhoneDevice(paired.DeviceId!, config));
        Assert.Null(service.ValidatePhoneToken(paired.PlainToken, config));
        Assert.Null(service.ValidatePhoneToken("token-completamente-invalido", config));
    }

    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("::1", true)]
    [InlineData("192.168.1.25", true)]
    [InlineData("10.0.0.15", true)]
    [InlineData("172.16.5.2", true)]
    [InlineData("172.31.255.254", true)]
    [InlineData("::ffff:192.168.0.10", true)]
    [InlineData("fe80::1", true)]
    [InlineData("fd12:3456:789a::1", true)]
    [InlineData("8.8.8.8", false)]
    [InlineData("172.32.0.1", false)]
    [InlineData("169.254.10.20", false)]
    [InlineData("100.64.0.2", false)]
    public void PrivateIpCheck_AllowsOnlyPrivateAndLoopbackAddresses(string ipText, bool expected)
    {
        var ip = IPAddress.Parse(ipText);
        Assert.Equal(expected, OriginHostValidator.IsPrivateOrLoopbackIp(ip));
    }

    [Fact]
    public void OriginHostValidator_AllowsLocalWifi_AndRejectsUnauthorizedHostOriginOrPublicIp()
    {
        var cfg = new AppConfig { PhonePort = 47800 };
        var localHosts = new[] { "192.168.1.50", "pc-sala", "pc-sala.local" };
        var lanPhoneIp = IPAddress.Parse("192.168.1.88");
        var publicIp = IPAddress.Parse("8.8.8.8");

        // Válido via Wi-Fi local (HTTP na porta correta)
        var okLan = OriginHostValidator.ValidatePhoneRequest(
            "192.168.1.50:47800",
            "http://192.168.1.50:47800",
            lanPhoneIp,
            localHosts,
            isWebSocketOrMutating: true,
            cfg);
        Assert.True(okLan.Allowed);

        // IP público sempre rejeitado (mesmo com Host/Origin batendo)
        var blockedPublic = OriginHostValidator.ValidatePhoneRequest(
            "192.168.1.50:47800",
            "http://192.168.1.50:47800",
            publicIp,
            localHosts,
            isWebSocketOrMutating: true,
            cfg);
        Assert.False(blockedPublic.Allowed);

        // Origin malicioso (CSWSH / CSRF)
        var badOrigin = OriginHostValidator.ValidatePhoneRequest(
            "192.168.1.50:47800",
            "http://evil.example.com:47800",
            lanPhoneIp,
            localHosts,
            isWebSocketOrMutating: true,
            cfg);
        Assert.False(badOrigin.Allowed);

        // Host desconhecido (DNS rebinding)
        var badHost = OriginHostValidator.ValidatePhoneRequest(
            "evil.example.com:47800",
            "http://evil.example.com:47800",
            lanPhoneIp,
            localHosts,
            isWebSocketOrMutating: true,
            cfg);
        Assert.False(badHost.Allowed);

        // Sem Origin em WebSocket rejeitado
        var missingOrigin = OriginHostValidator.ValidatePhoneRequest(
            "192.168.1.50:47800",
            null,
            lanPhoneIp,
            localHosts,
            isWebSocketOrMutating: true,
            cfg);
        Assert.False(missingOrigin.Allowed);

        // Origin em porta diferente (ex.: outro app local na porta 9999) rejeitado
        var wrongPort = OriginHostValidator.ValidatePhoneRequest(
            "192.168.1.50:47800",
            "http://192.168.1.50:9999",
            lanPhoneIp,
            localHosts,
            isWebSocketOrMutating: true,
            cfg);
        Assert.False(wrongPort.Allowed);

        // Origin loopback na porta correta aceito
        var okLoopback = OriginHostValidator.ValidatePhoneRequest(
            "127.0.0.1:47800",
            "http://127.0.0.1:47800",
            IPAddress.Loopback,
            localHosts,
            isWebSocketOrMutating: true,
            cfg);
        Assert.True(okLoopback.Allowed);
    }

    [Fact]
    public void LegacyConfigJson_WithOldTailscaleFields_DeserializesCleanly()
    {
        const string legacyJson = """
        {
          "PhonePort": 47800,
          "LocalPort": 47801,
          "TailscaleHost": "meu-pc.tail1234.ts.net",
          "AllowedTailscaleUserLogin": "usuario@example.com",
          "PairedDevices": [
            {
              "Id": "abc",
              "Name": "Meu iPhone",
              "TokenHashHex": "deadbeef",
              "TailscaleUser": "usuario@example.com"
            }
          ]
        }
        """;

        var cfg = JsonSerializer.Deserialize<AppConfig>(legacyJson);
        Assert.NotNull(cfg);
        Assert.Equal(47800, cfg!.PhonePort);
        Assert.Single(cfg.PairedDevices);
        Assert.Equal("Meu iPhone", cfg.PairedDevices[0].Name);
    }

    [Fact]
    public void OriginHostValidator_PanelRejectsNonLocalhostAndWrongPort()
    {
        var badHost = OriginHostValidator.ValidateLocalPanelRequest("192.168.1.50:47801", "http://192.168.1.50:47801", 47801, true);
        Assert.False(badHost.Allowed);

        var wrongPort = OriginHostValidator.ValidateLocalPanelRequest("127.0.0.1:47801", "http://127.0.0.1:47800", 47801, true);
        Assert.False(wrongPort.Allowed);

        var valid = OriginHostValidator.ValidateLocalPanelRequest("127.0.0.1:47801", "http://127.0.0.1:47801", 47801, true);
        Assert.True(valid.Allowed);
    }

    [Fact]
    public void OriginHostValidator_ExtensionChecksFixedId()
    {
        var ok = OriginHostValidator.ValidateExtensionWebSocket("127.0.0.1:47801", "chrome-extension://abcdefghijklmnopabcdefghijklmnop", "abcdefghijklmnopabcdefghijklmnop");
        Assert.True(ok.Allowed);

        var bad = OriginHostValidator.ValidateExtensionWebSocket("127.0.0.1:47801", "chrome-extension://outraextensao", "abcdefghijklmnopabcdefghijklmnop");
        Assert.False(bad.Allowed);
    }

    [Fact]
    public void PanelSessionToken_ValidatesOnlyIssuedTokens()
    {
        var service = new TokenService();
        var token = service.CreatePanelSessionToken();

        Assert.True(service.ValidatePanelSessionToken(token));
        Assert.False(service.ValidatePanelSessionToken("forged-token"));
        Assert.False(service.ValidatePanelSessionToken(null));
    }

    [Theory]
    [InlineData("/panel")]
    [InlineData("/panel/")]
    [InlineData("/panel/index.html")]
    [InlineData("/api/admin/state")]
    [InlineData("/api/admin/pair-code")]
    [InlineData("/api/diag/headers")]
    [InlineData("/api/extension/pair")]
    [InlineData("/ws/extension")]
    public void PhonePortPolicy_BlocksPanelAdminAndExtensionPaths(string blockedPath)
    {
        Assert.False(OriginHostValidator.IsPathAllowedOnPhonePort(blockedPath));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/index.html")]
    [InlineData("/api/pair")]
    [InlineData("/ws/phone")]
    public void PhonePortPolicy_AllowsPhonePaths(string allowedPath)
    {
        Assert.True(OriginHostValidator.IsPathAllowedOnPhonePort(allowedPath));
    }
}
