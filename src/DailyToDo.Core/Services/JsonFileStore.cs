using System.Text.Json;
using System.Text.Json.Serialization;
using DailyToDo.Core.Models;

namespace DailyToDo.Core.Services;

public interface IAppDataStore
{
    AppData Load();
    void Save(AppData data);
}

/// <summary>Single-file JSON persistence with atomic writes (tmp + move) and crash-safe load.</summary>
public class JsonFileStore : IAppDataStore
{
    private readonly string _filePath;
    private readonly JsonSerializerOptions _options;

    public JsonFileStore(string filePath)
    {
        _filePath = filePath;
        _options = new JsonSerializerOptions
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        };
    }

    public AppData Load()
    {
        if (!File.Exists(_filePath)) return new AppData();
        try
        {
            var json = File.ReadAllText(_filePath);
            var data = JsonSerializer.Deserialize<AppData>(json, _options);
            return data ?? new AppData();
        }
        catch
        {
            // Corrupt data file: back it up and start fresh rather than losing the app.
            try { File.Copy(_filePath, _filePath + ".bak", overwrite: true); } catch { /* ignore */ }
            return new AppData();
        }
    }

    public void Save(AppData data)
    {
        var dir = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var tmp = _filePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(data, _options));
        File.Move(tmp, _filePath, overwrite: true);
    }
}
