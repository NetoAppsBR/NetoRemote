using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using NetoRemote.Core.Media;

namespace NetoRemote.Core.Players;

public sealed record VlcStatusSnapshot(
    bool IsReachable,
    string State, // playing, paused, stopped
    string Title,
    string? CurrentFilePath,
    int PositionSeconds,
    int LengthSeconds,
    bool IsFullscreen,
    int PlaylistCount,
    int CurrentPlaylistIndex);

/// <summary>
/// Cliente HTTP local para o VLC (somente 127.0.0.1, Basic Auth ":senha").
/// Prefere sempre a API nativa do VLC e usa EpisodeOrdering quando não há próximo item na playlist.
/// </summary>
public sealed class VlcHttpClient
{
    private readonly HttpClient _http;

    public VlcHttpClient(HttpClient? httpClient = null)
    {
        _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
    }

    public async Task<VlcStatusSnapshot> GetStatusAsync(int port, string password, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(password))
            return EmptyUnreachable();

        try
        {
            var statusJson = await SendGetAsync(port, password, "/requests/status.json", ct);
            if (statusJson is null) return EmptyUnreachable();

            using var statusDoc = JsonDocument.Parse(statusJson);
            var root = statusDoc.RootElement;

            var state = root.TryGetProperty("state", out var st) ? st.GetString() ?? "stopped" : "stopped";
            var time = root.TryGetProperty("time", out var tm) && tm.TryGetInt32(out var t) ? t : 0;
            var length = root.TryGetProperty("length", out var ln) && ln.TryGetInt32(out var l) ? l : 0;
            var fullscreen = root.TryGetProperty("fullscreen", out var fs) &&
                             (fs.ValueKind == JsonValueKind.True || (fs.ValueKind == JsonValueKind.Number && fs.GetInt32() != 0));

            var title = ExtractTitle(root) ?? "VLC";
            var (filePath, playlistCount, currentIdx) = await TryReadPlaylistInfoAsync(port, password, ct);

            return new VlcStatusSnapshot(true, state, title, filePath, time, length, fullscreen, playlistCount, currentIdx);
        }
        catch
        {
            return EmptyUnreachable();
        }
    }

    public async Task<(bool Ok, string Message)> ExecuteActionAsync(
        int port,
        string password,
        string action,
        int skipIntroSeconds = 85,
        CancellationToken ct = default)
    {
        try
        {
            var status = await GetStatusAsync(port, password, ct);
            if (!status.IsReachable)
                return (false, "VLC não está aberto ou a interface HTTP local não está ativa.");

            switch (action.ToLowerInvariant())
            {
                case "play":
                    if (status.State.Equals("playing", StringComparison.OrdinalIgnoreCase))
                        return (true, "VLC já está reproduzindo.");
                    var playCmd = status.State.Equals("paused", StringComparison.OrdinalIgnoreCase)
                        ? "pl_forceresume"
                        : "pl_play";
                    if (await SendGetAsync(port, password, $"/requests/status.json?command={playCmd}", ct) is null)
                        return (false, "VLC recusou o comando de reproduzir.");
                    return (true, $"VLC reproduzindo: {status.Title}");

                case "pause":
                    if (!status.State.Equals("playing", StringComparison.OrdinalIgnoreCase))
                        return (true, "VLC já está pausado.");
                    if (await SendGetAsync(port, password, "/requests/status.json?command=pl_forcepause", ct) is null)
                        return (false, "VLC recusou o comando de pausar.");
                    return (true, $"VLC pausado: {status.Title}");

                case "stop":
                    if (status.State.Equals("stopped", StringComparison.OrdinalIgnoreCase))
                        return (true, "VLC já está parado.");
                    if (await SendGetAsync(port, password, "/requests/status.json?command=pl_stop", ct) is null)
                        return (false, "VLC recusou o comando de parar.");
                    return (true, $"VLC parado: {status.Title}");

                case "seek_back":
                    if (await SendGetAsync(port, password, "/requests/status.json?command=seek&val=-10", ct) is null)
                        return (false, "Falha ao voltar 10 s no VLC.");
                    return (true, "VLC: voltou 10 s.");

                case "seek_forward":
                    if (await SendGetAsync(port, password, "/requests/status.json?command=seek&val=%2B10", ct) is null)
                        return (false, "Falha ao avançar 10 s no VLC.");
                    return (true, "VLC: avançou 10 s.");

                case "skip_intro":
                {
                    var clamped = Math.Clamp(skipIntroSeconds, 5, 300);
                    if (await SendGetAsync(port, password, $"/requests/status.json?command=seek&val=%2B{clamped}", ct) is null)
                        return (false, "Falha ao pular abertura no VLC.");
                    return (true, $"VLC: avançou {clamped} s (pular abertura).");
                }

                case "start_over":
                    if (await SendGetAsync(port, password, "/requests/status.json?command=seek&val=0", ct) is null)
                        return (false, "Falha ao recomeçar o vídeo no VLC.");
                    return (true, "VLC: vídeo recomeçado.");

                case "fullscreen":
                    if (await SendGetAsync(port, password, "/requests/status.json?command=fullscreen", ct) is null)
                        return (false, "Falha ao alternar tela cheia no VLC.");
                    return (true, "VLC: tela cheia alternada via API.");

                case "previous":
                    if (status.CurrentPlaylistIndex > 0)
                    {
                        if (await SendGetAsync(port, password, "/requests/status.json?command=pl_previous", ct) is null)
                            return (false, "Falha ao voltar item no VLC.");
                        return (true, "VLC: item anterior da playlist.");
                    }
                    return (false, "Não há episódio anterior na playlist do VLC.");

                case "next":
                    if (status.PlaylistCount > 1 && status.CurrentPlaylistIndex >= 0 && status.CurrentPlaylistIndex + 1 < status.PlaylistCount)
                    {
                        if (await SendGetAsync(port, password, "/requests/status.json?command=pl_next", ct) is null)
                            return (false, "Falha ao avançar playlist no VLC.");
                        return (true, "VLC: próximo item da playlist.");
                    }

                    // Sem próximo item na playlist -> procurar próximo arquivo da pasta (Seção 9)
                    if (string.IsNullOrWhiteSpace(status.CurrentFilePath))
                        return (false, "Não consegui identificar o arquivo local atual no VLC.");

                    var nextEp = EpisodeOrdering.FindNextEpisode(status.CurrentFilePath);
                    if (!nextEp.Found || string.IsNullOrWhiteSpace(nextEp.NextFilePath))
                        return (false, nextEp.Message);

                    var fileUri = new Uri(nextEp.NextFilePath).AbsoluteUri;
                    if (await SendGetAsync(port, password, $"/requests/status.json?command=in_play&input={Uri.EscapeDataString(fileUri)}", ct) is null)
                        return (false, "VLC recusou abrir o próximo episódio.");

                    await Task.Delay(250, ct);

                    // Põe em tela cheia conforme requisito da Seção 9 / Teste 10
                    var after = await GetStatusAsync(port, password, ct);
                    if (after.IsReachable && !after.IsFullscreen)
                        await SendGetAsync(port, password, "/requests/status.json?command=fullscreen", ct);

                    return (true, $"VLC abriu {Path.GetFileName(nextEp.NextFilePath)} em tela cheia.");

                case "skip_ad":
                    return (false, "Pular anúncio não se aplica a arquivos locais no VLC.");

                default:
                    return (false, $"Ação '{action}' não suportada no VLC.");
            }
        }
        catch (Exception ex)
        {
            return (false, $"Erro ao comunicar com o VLC: {ex.Message}");
        }
    }

    private async Task<string?> SendGetAsync(int port, string password, string relativePath, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"http://127.0.0.1:{port}{relativePath}");
        var auth = Convert.ToBase64String(Encoding.UTF8.GetBytes(":" + password));
        req.Headers.Authorization = new AuthenticationHeaderValue("Basic", auth);

        using var res = await _http.SendAsync(req, ct);
        if (!res.IsSuccessStatusCode) return null;
        return await res.Content.ReadAsStringAsync(ct);
    }

    private async Task<(string? CurrentFilePath, int Count, int CurrentIndex)> TryReadPlaylistInfoAsync(
        int port, string password, CancellationToken ct)
    {
        try
        {
            var json = await SendGetAsync(port, password, "/requests/playlist.json", ct);
            if (json is null) return (null, 0, -1);

            using var doc = JsonDocument.Parse(json);
            var playlistRoot = FindPlaylistSubtree(doc.RootElement);
            var leaves = new List<(string? Uri, bool Current)>();
            CollectLeaves(playlistRoot, leaves);

            var currentIdx = leaves.FindIndex(l => l.Current);
            string? path = null;
            if (currentIdx >= 0 && !string.IsNullOrWhiteSpace(leaves[currentIdx].Uri))
            {
                if (Uri.TryCreate(leaves[currentIdx].Uri, UriKind.Absolute, out var uri) && uri.IsFile)
                    path = uri.LocalPath;
            }

            return (path, leaves.Count, currentIdx);
        }
        catch
        {
            return (null, 0, -1);
        }
    }

    private static JsonElement FindPlaylistSubtree(JsonElement root)
    {
        // Filtra pelo nó "Playlist" para não contabilizar itens da "Media Library" do VLC
        if (root.ValueKind == JsonValueKind.Object &&
            root.TryGetProperty("children", out var children) &&
            children.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in children.EnumerateArray())
            {
                if (child.TryGetProperty("name", out var nameEl) &&
                    string.Equals(nameEl.GetString(), "Playlist", StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }
            }
        }
        return root;
    }

    private static void CollectLeaves(JsonElement node, List<(string? Uri, bool Current)> leaves)
    {
        if (node.ValueKind != JsonValueKind.Object) return;
        if (node.TryGetProperty("type", out var typeEl) && typeEl.GetString() == "leaf")
        {
            var uri = node.TryGetProperty("uri", out var u) ? u.GetString() : null;
            var current = node.TryGetProperty("current", out var c) && c.GetString() == "current";
            leaves.Add((uri, current));
            return;
        }

        if (node.TryGetProperty("children", out var children) && children.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in children.EnumerateArray())
                CollectLeaves(child, leaves);
        }
    }

    private static string? ExtractTitle(JsonElement root)
    {
        if (root.TryGetProperty("information", out var info) &&
            info.TryGetProperty("category", out var cat) &&
            cat.TryGetProperty("meta", out var meta))
        {
            if (meta.TryGetProperty("title", out var t) && !string.IsNullOrWhiteSpace(t.GetString()))
                return t.GetString();
            if (meta.TryGetProperty("filename", out var f) && !string.IsNullOrWhiteSpace(f.GetString()))
                return f.GetString();
        }
        return null;
    }

    private static VlcStatusSnapshot EmptyUnreachable() =>
        new(false, "stopped", "", null, 0, 0, false, 0, -1);
}
