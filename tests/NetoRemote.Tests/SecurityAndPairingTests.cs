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

        var first = service.RedeemPhoneCode(active.Code, "Meu iPhone", "usuario@example.com", config);
        Assert.True(first.Success);
        Assert.False(string.IsNullOrWhiteSpace(first.PlainToken));

        // Guarda apenas o hash, nunca o token puro
        Assert.Single(config.PairedDevices);
        Assert.NotEqual(first.PlainToken, config.PairedDevices[0].TokenHashHex);
        Assert.NotNull(service.ValidatePhoneToken(first.PlainToken, config));

        // Uso único: segunda tentativa com o mesmo código falha
        var second = service.RedeemPhoneCode(active.Code, "Outro", null, config);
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
        var res = service.RedeemPhoneCode(active.Code, "iPhone", null, config);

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

        Assert.False(service.RedeemPhoneCode(wrong, "A", null, config).Success);
        Assert.False(service.RedeemPhoneCode(wrong, "A", null, config).Success);
        Assert.False(service.RedeemPhoneCode(wrong, "A", null, config).Success);

        // Mesmo o código correto agora deve ser rejeitado
        var fourth = service.RedeemPhoneCode(active.Code, "A", null, config);
        Assert.False(fourth.Success);
    }

    [Fact]
    public void RevokeDevice_InvalidatesPreviouslyValidToken()
    {
        var service = new TokenService();
        var config = new AppConfig();
        var active = service.GeneratePairingCode();
        var paired = service.RedeemPhoneCode(active.Code, "iPhone", null, config);

        Assert.NotNull(service.ValidatePhoneToken(paired.PlainToken, config));
        Assert.True(service.RevokePhoneDevice(paired.DeviceId!, config));
        Assert.Null(service.ValidatePhoneToken(paired.PlainToken, config));
        Assert.Null(service.ValidatePhoneToken("token-completamente-invalido", config));
    }

    [Fact]
    public void OriginHostValidator_RejectsUnauthorizedHostAndOrigin()
    {
        var cfg = new AppConfig
        {
            TailscaleHost = "meu-pc.tail1234.ts.net",
            AllowedTailscaleUserLogin = "usuario@example.com"
        };

        // Válido via Tailscale HTTPS com login correto
        var ok = OriginHostValidator.ValidatePhoneRequest(
            "meu-pc.tail1234.ts.net",
            "https://meu-pc.tail1234.ts.net",
            "usuario@example.com",
            isWebSocketOrMutating: true,
            cfg);
        Assert.True(ok.Allowed);

        // Origin malicioso (CSWSH / CSRF)
        var badOrigin = OriginHostValidator.ValidatePhoneRequest(
            "meu-pc.tail1234.ts.net",
            "https://evil.example.com",
            "usuario@example.com",
            isWebSocketOrMutating: true,
            cfg);
        Assert.False(badOrigin.Allowed);

        // HTTP inseguro em host .ts.net
        var httpOrigin = OriginHostValidator.ValidatePhoneRequest(
            "meu-pc.tail1234.ts.net",
            "http://meu-pc.tail1234.ts.net",
            "usuario@example.com",
            isWebSocketOrMutating: true,
            cfg);
        Assert.False(httpOrigin.Allowed);

        // Outro usuário do Tailscale rejeitado (Melhoria 4)
        var wrongUser = OriginHostValidator.ValidatePhoneRequest(
            "meu-pc.tail1234.ts.net",
            "https://meu-pc.tail1234.ts.net",
            "outro@example.com",
            isWebSocketOrMutating: true,
            cfg);
        Assert.False(wrongUser.Allowed);

        // Sem Origin em WebSocket rejeitado
        var missingOrigin = OriginHostValidator.ValidatePhoneRequest(
            "meu-pc.tail1234.ts.net",
            null,
            "usuario@example.com",
            isWebSocketOrMutating: true,
            cfg);
        Assert.False(missingOrigin.Allowed);

        // Origin loopback em porta diferente (ex.: outro app local na porta 9999) rejeitado
        var wrongLoopbackPort = OriginHostValidator.ValidatePhoneRequest(
            "127.0.0.1:47800",
            "http://127.0.0.1:9999",
            null,
            isWebSocketOrMutating: true,
            cfg);
        Assert.False(wrongLoopbackPort.Allowed);

        // Origin loopback na porta correta aceito
        var okLoopback = OriginHostValidator.ValidatePhoneRequest(
            "127.0.0.1:47800",
            "http://127.0.0.1:47800",
            null,
            isWebSocketOrMutating: true,
            cfg);
        Assert.True(okLoopback.Allowed);
    }

    [Fact]
    public void OriginHostValidator_PanelRejectsNonLocalhostAndWrongPort()
    {
        var badHost = OriginHostValidator.ValidateLocalPanelRequest("meu-pc.tail1234.ts.net", "https://meu-pc.tail1234.ts.net", 47801, true);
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
