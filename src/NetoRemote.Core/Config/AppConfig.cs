using System.Text.Json.Serialization;

namespace NetoRemote.Core.Config;

public sealed class AppConfig
{
    public int PhonePort { get; set; } = 47800;
    public int LocalPort { get; set; } = 47801;
    public string? TailscaleHost { get; set; }
    public string? AllowedTailscaleUserLogin { get; set; }
    public string ExtensionFixedId { get; set; } = "gjlmoabciclopoecegbajjlhdobkapkd";
    public int LocalSkipIntroSeconds { get; set; } = 85;
    public bool AdminControlEnabled { get; set; } = false;

    public List<PairedDeviceRecord> PairedDevices { get; set; } = [];
    public List<PairedExtensionRecord> PairedExtensions { get; set; } = [];

    // Segredos protegidos via DPAPI (Base64 cifrado) — NUNCA texto puro em disco!
    public string? SinricAppKeyProtected { get; set; }
    public string? SinricAppSecretProtected { get; set; }
    public string? SinricDeviceId { get; set; }

    public VlcConfig Vlc { get; set; } = new();
    public List<RegisteredAppShortcut> Apps { get; set; } = [];
    public List<MacroDefinition> Macros { get; set; } = [];
}

public sealed class VlcConfig
{
    public bool Enabled { get; set; } = true;
    public int HttpPort { get; set; } = 8080;
    public string? PasswordProtected { get; set; }
    public string? ExecutablePath { get; set; }
}

public sealed class PairedDeviceRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "iPhone";
    public string TokenHashHex { get; set; } = "";
    public DateTimeOffset PairedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? LastSeenUtc { get; set; }
    public string? TailscaleUser { get; set; }
}

public sealed class PairedExtensionRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string BrowserName { get; set; } = "Brave";
    public string TokenHashHex { get; set; } = "";
    public DateTimeOffset PairedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class RegisteredAppShortcut
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "url"; // "app" ou "url"
    public string Target { get; set; } = "";
    public string? Arguments { get; set; }
    public string Icon { get; set; } = "🚀";
}

public sealed class MacroDefinition
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Icon { get; set; } = "⚡";
    public List<MacroStep> Steps { get; set; } = [];
}

public sealed class MacroStep
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = "key"; // "key", "combo", "app", "delay"
    [JsonPropertyName("value")]
    public string Value { get; set; } = "";
    [JsonPropertyName("delayMs")]
    public int DelayMs { get; set; } = 0;
}
