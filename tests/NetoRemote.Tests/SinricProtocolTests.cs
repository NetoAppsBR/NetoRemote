using System.Text.Json;
using NetoRemote.Core.Sinric;
using Xunit;

namespace NetoRemote.Tests;

public sealed class SinricProtocolTests
{
    private const string Secret = "super-secret-sinric-test-key-123456";
    private const string DeviceId = "64b1234567890abcdef12345";

    private static string BuildSignedRequest(
        string action,
        object value,
        string deviceId = DeviceId,
        string secret = Secret,
        long? createdAt = null,
        string? replyToken = null,
        string type = "request")
    {
        var ts = createdAt ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var token = replyToken ?? Guid.NewGuid().ToString("N");
        var payloadObj = new Dictionary<string, object?>
        {
            ["action"] = action,
            ["createdAt"] = ts,
            ["deviceId"] = deviceId,
            ["replyToken"] = token,
            ["type"] = type,
            ["value"] = value
        };
        var payloadJson = JsonSerializer.Serialize(payloadObj);
        var hmac = SinricProtocol.ComputeHmacBase64(payloadJson, secret);
        return $"{{\"header\":{{\"payloadVersion\":2,\"signatureVersion\":1}},\"payload\":{payloadJson},\"signature\":{{\"HMAC\":{JsonSerializer.Serialize(hmac)}}}}}";
    }

    [Fact]
    public void VerifyAndParse_ValidSignatureAndTimestamp_AcceptsCommand()
    {
        var protocol = new SinricProtocol();
        var now = DateTimeOffset.UtcNow;
        var json = BuildSignedRequest("mediaControl", new { control = "Next" }, createdAt: now.ToUnixTimeSeconds());

        var result = protocol.VerifyAndParseRequest(json, DeviceId, Secret, now);

        Assert.True(result.IsValid);
        Assert.NotNull(result.Command);
        Assert.Equal(SinricActionKind.MediaNext, result.Command!.Kind);
    }

    [Fact]
    public void VerifyAndParse_TamperedPayload_Rejects()
    {
        var protocol = new SinricProtocol();
        var now = DateTimeOffset.UtcNow;
        var json = BuildSignedRequest("mediaControl", new { control = "Pause" }, createdAt: now.ToUnixTimeSeconds());
        var tampered = json.Replace("Pause", "Play");

        var result = protocol.VerifyAndParseRequest(tampered, DeviceId, Secret, now);

        Assert.False(result.IsValid);
        Assert.Contains("HMAC", result.RejectionReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void VerifyAndParse_WrongDeviceId_IsRejectedForOtherProjectIsolation()
    {
        var protocol = new SinricProtocol();
        var now = DateTimeOffset.UtcNow;
        var json = BuildSignedRequest("setPowerState", new { state = "Off" }, deviceId: "other-project-device-id", createdAt: now.ToUnixTimeSeconds());

        var result = protocol.VerifyAndParseRequest(json, DeviceId, Secret, now);

        Assert.False(result.IsValid);
        Assert.Contains("Device ID", result.RejectionReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void VerifyAndParse_OldTimestamp_IsRejected()
    {
        var protocol = new SinricProtocol(TimeSpan.FromSeconds(60));
        var now = DateTimeOffset.UtcNow;
        var oldTs = now.AddSeconds(-120).ToUnixTimeSeconds();
        var json = BuildSignedRequest("setPowerState", new { state = "Off" }, createdAt: oldTs);

        var result = protocol.VerifyAndParseRequest(json, DeviceId, Secret, now);

        Assert.False(result.IsValid);
        Assert.Contains("expirada", result.RejectionReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void VerifyAndParse_DuplicateReplyToken_IsRejected()
    {
        var protocol = new SinricProtocol();
        var now = DateTimeOffset.UtcNow;
        var json = BuildSignedRequest("setPowerState", new { state = "Off" }, createdAt: now.ToUnixTimeSeconds(), replyToken: "same-token-1");

        var first = protocol.VerifyAndParseRequest(json, DeviceId, Secret, now);
        var second = protocol.VerifyAndParseRequest(json, DeviceId, Secret, now);

        Assert.True(first.IsValid);
        Assert.False(second.IsValid);
        Assert.Contains("repetida", second.RejectionReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryHandleTimestampMessage_AdjustsClockOffset()
    {
        var protocol = new SinricProtocol();
        var localNow = DateTimeOffset.FromUnixTimeSeconds(1_700_000_000);
        var handled = protocol.TryHandleTimestampMessage("{\"timestamp\": 1700000300}", localNow);

        Assert.True(handled);
        Assert.Equal(300, protocol.ServerClockOffsetSeconds);

        var json = BuildSignedRequest("mediaControl", new { control = "Play" }, createdAt: 1_700_000_300);
        var parsed = protocol.VerifyAndParseRequest(json, DeviceId, Secret, localNow);
        Assert.True(parsed.IsValid);
    }

    [Theory]
    [InlineData("Play", SinricActionKind.MediaPlay)]
    [InlineData("Pause", SinricActionKind.MediaPause)]
    [InlineData("Stop", SinricActionKind.MediaStop)]
    [InlineData("Next", SinricActionKind.MediaNext)]
    [InlineData("Previous", SinricActionKind.MediaPrevious)]
    [InlineData("FastForward", SinricActionKind.MediaFastForward)]
    [InlineData("Rewind", SinricActionKind.MediaRewind)]
    [InlineData("StartOver", SinricActionKind.MediaStartOver)]
    public void MapCommand_AllMediaControls_NeverMapToPower(string control, SinricActionKind expected)
    {
        var protocol = new SinricProtocol();
        var now = DateTimeOffset.UtcNow;
        var json = BuildSignedRequest("mediaControl", new { control }, createdAt: now.ToUnixTimeSeconds());

        var res = protocol.VerifyAndParseRequest(json, DeviceId, Secret, now);

        Assert.True(res.IsValid);
        Assert.Equal(expected, res.Command!.Kind);
        Assert.NotEqual(SinricActionKind.PowerOff, res.Command.Kind);
        Assert.NotEqual(SinricActionKind.PowerOn, res.Command.Kind);
    }

    [Fact]
    public void MapCommand_VolumeAndPowerActions_MapCorrectly()
    {
        var protocol = new SinricProtocol();
        var now = DateTimeOffset.UtcNow;

        var setVol = protocol.VerifyAndParseRequest(BuildSignedRequest("setVolume", new { volume = 45 }, createdAt: now.ToUnixTimeSeconds()), DeviceId, Secret, now);
        var adjVol = protocol.VerifyAndParseRequest(BuildSignedRequest("adjustVolume", new { volume = -10 }, createdAt: now.ToUnixTimeSeconds()), DeviceId, Secret, now);
        var mute = protocol.VerifyAndParseRequest(BuildSignedRequest("setMute", new { mute = true }, createdAt: now.ToUnixTimeSeconds()), DeviceId, Secret, now);
        var off = protocol.VerifyAndParseRequest(BuildSignedRequest("setPowerState", new { state = "Off" }, createdAt: now.ToUnixTimeSeconds()), DeviceId, Secret, now);
        var on = protocol.VerifyAndParseRequest(BuildSignedRequest("setPowerState", new { state = "On" }, createdAt: now.ToUnixTimeSeconds()), DeviceId, Secret, now);

        Assert.Equal(SinricActionKind.VolumeSet, setVol.Command!.Kind);
        Assert.Equal(45, setVol.Command.VolumeValue);

        Assert.Equal(SinricActionKind.VolumeAdjust, adjVol.Command!.Kind);
        Assert.Equal(-10, adjVol.Command.VolumeDelta);

        Assert.Equal(SinricActionKind.VolumeMute, mute.Command!.Kind);
        Assert.True(mute.Command.MuteValue);

        Assert.Equal(SinricActionKind.PowerOff, off.Command!.Kind);
        Assert.Equal(SinricActionKind.PowerOn, on.Command!.Kind);
    }

    [Fact]
    public void BuildSignedResponseJson_ProducesVerifiableHmac()
    {
        var protocol = new SinricProtocol();
        var now = DateTimeOffset.UtcNow;
        var req = protocol.VerifyAndParseRequest(
            BuildSignedRequest("mediaControl", new { control = "Pause" }, createdAt: now.ToUnixTimeSeconds()),
            DeviceId, Secret, now).Command!;

        var responseJson = protocol.BuildSignedResponseJson(req, true, "OK", new { control = "Pause" }, Secret, now);
        using var doc = JsonDocument.Parse(responseJson);
        var rawPayload = doc.RootElement.GetProperty("payload").GetRawText();
        var hmac = doc.RootElement.GetProperty("signature").GetProperty("HMAC").GetString()!;

        Assert.True(SinricProtocol.VerifyHmac(rawPayload, hmac, Secret));
        Assert.Equal("response", doc.RootElement.GetProperty("payload").GetProperty("type").GetString());
        Assert.Equal(req.ReplyToken, doc.RootElement.GetProperty("payload").GetProperty("replyToken").GetString());
    }
}
