using System.Text.Json;

namespace NetoRemote.Core.Sinric;

public enum SinricActionKind
{
    Unknown,
    MediaPlay,
    MediaPause,
    MediaStop,
    MediaNext,
    MediaPrevious,
    MediaFastForward,
    MediaRewind,
    MediaStartOver,
    VolumeSet,
    VolumeAdjust,
    VolumeMute,
    PowerOff,
    PowerOn
}

public sealed record SinricMappedCommand(
    SinricActionKind Kind,
    string RawAction,
    string? RawControl,
    int? VolumeValue,
    int? VolumeDelta,
    bool? MuteValue,
    string DeviceId,
    string ReplyToken,
    long CreatedAtUtcSeconds,
    JsonElement RawValue);

public sealed record SinricVerificationResult(
    bool IsValid,
    string? RejectionReason,
    SinricMappedCommand? Command,
    string? RawAction,
    string? RawDeviceId);

public sealed record SinricCommandLogEntry(
    DateTimeOffset TimestampUtc,
    bool Accepted,
    string RawAction,
    string MappedAction,
    string? DeviceId,
    string? Details);

public sealed record SinricCredentials(
    string AppKey,
    string AppSecret,
    string DeviceId)
{
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(AppKey) &&
        !string.IsNullOrWhiteSpace(AppSecret) &&
        !string.IsNullOrWhiteSpace(DeviceId);
}
