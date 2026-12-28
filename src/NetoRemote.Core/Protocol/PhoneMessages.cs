using System.Text.Json;

namespace NetoRemote.Core.Protocol;

public sealed record ParsedPhoneMessage(
    string Type,
    JsonElement Root,
    string? Error = null)
{
    public bool IsValid => Error is null && !string.IsNullOrWhiteSpace(Type);

    public string? GetString(string prop) =>
        Root.ValueKind == JsonValueKind.Object &&
        Root.TryGetProperty(prop, out var el) &&
        el.ValueKind == JsonValueKind.String
            ? el.GetString()
            : null;

    public int? GetInt(string prop) =>
        Root.ValueKind == JsonValueKind.Object &&
        Root.TryGetProperty(prop, out var el) &&
        el.ValueKind == JsonValueKind.Number &&
        el.TryGetInt32(out var val)
            ? val
            : null;

    public double? GetDouble(string prop) =>
        Root.ValueKind == JsonValueKind.Object &&
        Root.TryGetProperty(prop, out var el) &&
        el.ValueKind == JsonValueKind.Number &&
        el.TryGetDouble(out var val)
            ? val
            : null;

    public bool? GetBool(string prop) =>
        Root.ValueKind == JsonValueKind.Object &&
        Root.TryGetProperty(prop, out var el) &&
        (el.ValueKind == JsonValueKind.True || el.ValueKind == JsonValueKind.False)
            ? el.GetBoolean()
            : null;

    public List<string> GetStringArray(string prop)
    {
        var result = new List<string>();
        if (Root.ValueKind == JsonValueKind.Object &&
            Root.TryGetProperty(prop, out var el) &&
            el.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in el.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
                    result.Add(item.GetString()!);
            }
        }
        return result;
    }
}

public static class PhoneProtocol
{
    private static readonly HashSet<string> AllowedTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "auth",
        "ping",
        "mouse_move",
        "mouse_button",
        "mouse_click",
        "mouse_scroll",
        "text_unicode",
        "key_press",
        "key_hold",
        "key_combo",
        "media_action",
        "volume_set",
        "volume_adjust",
        "volume_mute",
        "browser_action",
        "presentation_action",
        "clipboard_send",
        "clipboard_get",
        "window_list",
        "window_focus",
        "app_launch",
        "macro_run",
        "power_action",
        "power_cancel",
        "status_request"
    };

    public static ParsedPhoneMessage Parse(string rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
            return new ParsedPhoneMessage("", default, "Mensagem vazia");

        if (rawJson.Length > 32_768)
            return new ParsedPhoneMessage("", default, "Mensagem excede limite de 32 KB");

        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return new ParsedPhoneMessage("", default, "Mensagem JSON deve ser um objeto");

            if (!doc.RootElement.TryGetProperty("type", out var typeProp) || typeProp.ValueKind != JsonValueKind.String)
                return new ParsedPhoneMessage("", default, "Campo 'type' obrigatório");

            var type = typeProp.GetString()?.Trim() ?? "";
            if (!AllowedTypes.Contains(type))
                return new ParsedPhoneMessage(type, default, $"Tipo de comando desconhecido: {type}");

            return new ParsedPhoneMessage(type.ToLowerInvariant(), doc.RootElement.Clone());
        }
        catch (JsonException ex)
        {
            return new ParsedPhoneMessage("", default, $"JSON inválido: {ex.Message}");
        }
    }
}
