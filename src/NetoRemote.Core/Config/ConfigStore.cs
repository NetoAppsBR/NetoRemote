using System.Text.Json;

namespace NetoRemote.Core.Config;

/// <summary>
/// Persistência atômica e segura da configuração em JSON (grava em arquivo temporário e substitui),
/// protegendo contra corrupção em caso de queda de energia.
/// </summary>
public sealed class ConfigStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _filePath;
    private readonly object _lock = new();
    private AppConfig _current;

    public ConfigStore(string filePath)
    {
        _filePath = filePath;
        _current = LoadFromDisk();
    }

    public string FilePath => _filePath;

    public AppConfig Current
    {
        get
        {
            lock (_lock) return _current;
        }
    }

    public void Update(Action<AppConfig> mutator)
    {
        lock (_lock)
        {
            mutator(_current);
            SaveToDiskLocked(_current);
        }
    }

    public void Save()
    {
        lock (_lock)
        {
            SaveToDiskLocked(_current);
        }
    }

    private AppConfig LoadFromDisk()
    {
        try
        {
            if (File.Exists(_filePath))
            {
                var json = File.ReadAllText(_filePath);
                var loaded = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
                if (loaded is not null)
                    return loaded;
            }
        }
        catch
        {
            // Se o arquivo estiver corrompido, faz backup antes de recriar
            try
            {
                if (File.Exists(_filePath))
                    File.Copy(_filePath, _filePath + ".corrupt." + DateTime.UtcNow.ToString("yyyyMMddHHmmss"), overwrite: true);
            }
            catch { }
        }

        return new AppConfig();
    }

    private void SaveToDiskLocked(AppConfig cfg)
    {
        var dir = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var tempFile = _filePath + ".tmp";
        var json = JsonSerializer.Serialize(cfg, JsonOptions);
        File.WriteAllText(tempFile, json);
        File.Move(tempFile, _filePath, overwrite: true);
    }
}
