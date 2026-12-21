using System.Text.Json;
using System.Text.Json.Serialization;
using MusicDownloader.Core.Models;

namespace MusicDownloader.Core.Services;

/// <summary>Historia pobrań i konwersji (plik history.json).</summary>
public sealed class HistoryService
{
    private const int MaxEntries = 1000;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        PropertyNameCaseInsensitive = true,
    };

    private readonly object _gate = new();
    private readonly List<HistoryEntry> _entries = new();

    public string FilePath { get; }

    /// <summary>Wywoływane po każdej zmianie historii (może być z wątku w tle).</summary>
    public event Action? Changed;

    public HistoryService(string? filePath = null)
    {
        FilePath = filePath ?? AppPaths.HistoryFile;
        Load();
    }

    public IReadOnlyList<HistoryEntry> GetAll()
    {
        lock (_gate)
            return _entries.OrderByDescending(e => e.CompletedAt).ToList();
    }

    public void Add(HistoryEntry entry)
    {
        lock (_gate)
        {
            _entries.RemoveAll(e => e.Id == entry.Id);
            _entries.Insert(0, entry);
            if (_entries.Count > MaxEntries)
                _entries.RemoveRange(MaxEntries, _entries.Count - MaxEntries);
            SaveCore();
        }
        Changed?.Invoke();
    }

    public void Remove(Guid id)
    {
        bool removed;
        lock (_gate)
        {
            removed = _entries.RemoveAll(e => e.Id == id) > 0;
            if (removed)
                SaveCore();
        }
        if (removed)
            Changed?.Invoke();
    }

    public void Clear()
    {
        lock (_gate)
        {
            if (_entries.Count == 0)
                return;
            _entries.Clear();
            SaveCore();
        }
        Changed?.Invoke();
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(FilePath))
                return;
            var json = File.ReadAllText(FilePath);
            var list = JsonSerializer.Deserialize<List<HistoryEntry>>(json, Options);
            if (list is not null)
            {
                lock (_gate)
                {
                    _entries.Clear();
                    _entries.AddRange(list);
                }
            }
        }
        catch
        {
            // ignore
        }
    }

    private void SaveCore()
    {
        try
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(_entries, Options));
            File.Move(tmp, FilePath, overwrite: true);
        }
        catch
        {
            // ignore
        }
    }
}
