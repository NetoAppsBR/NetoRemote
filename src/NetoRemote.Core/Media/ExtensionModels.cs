namespace NetoRemote.Core.Media;

public sealed record ExtensionTabState(
    int TabId,
    int WindowId,
    string Site,
    string Title,
    bool Playing,
    bool HasAudio,
    bool AdSkipAvailable,
    bool StillWatchingVisible,
    bool IsFocused,
    DateTimeOffset UpdatedAtUtc);

public sealed record ExtensionCommandResult(
    bool Ok,
    string Message,
    bool NeedsServerKey = false,
    bool NeedsServerFullscreenKey = false,
    string? Key = null);
