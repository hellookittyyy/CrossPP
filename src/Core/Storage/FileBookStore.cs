using System.Text.Json;
using Core.Abstractions;
using Core.Domain;
using Core.Dto;

namespace Core.Storage;

/// <summary>
/// Сховище примірників у JSON-файлі. Шлях приходить ззовні (з конфігурації через Cli),
/// сховище його не вигадує. Кеш у пам'яті + ледаче завантаження + атомарний запис.
/// Контракт IBookStore лишається синхронним.
/// </summary>
public sealed class FileBookStore : IBookStore
{
    private readonly Dictionary<string, BookCopy> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _path;
    private bool _loaded;

    public FileBookStore(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = Path.GetFullPath(path);
    }

    public string FilePath => _path;

    private void EnsureLoaded()
    {
        if (_loaded) return;
        if (!File.Exists(_path)) { _loaded = true; return; }

        List<BookCopyDto?> dtos;
        try
        {
            dtos = JsonSerializer.Deserialize<List<BookCopyDto?>>(File.ReadAllText(_path), CatalogJson.Options) ?? [];
        }
        catch (JsonException ex)
        {
            throw new StorageException(
                $"Файл сховища {_path} пошкоджено (рядок {ex.LineNumber + 1}, позиція {ex.BytePositionInLine}). " +
                "Виправте або видаліть його — під час наступного запуску буде створено новий.", ex);
        }

        _cache.Clear();
        for (var i = 0; i < dtos.Count; i++)
        {
            var dto = dtos[i] ?? throw new DomainException($"Файл сховища, запис {i + 1}: порожній запис (null).");
            BookCopy copy;
            try
            {
                copy = BookCopy.FromDto(dto);   // повторно перевіряє інваріанти
            }
            catch (ArgumentException ex)
            {
                throw new DomainException($"Файл сховища, запис {i + 1} (id {dto.Id}): {CatalogJson.Describe(ex)}", ex);
            }
            _cache[copy.Id] = copy;
        }
        _loaded = true;
    }

    /// <summary>.tmp + File.Move: при збої посеред запису старий файл лишається цілим.</summary>
    private void Flush() =>
        CatalogJson.WriteAtomic(_path, _cache.Values.Select(p => p.ToDto()).ToList());

    public IReadOnlyList<BookCopy> List()
    {
        EnsureLoaded();
        return _cache.Values.ToList();
    }

    public BookCopy? GetById(string id)
    {
        EnsureLoaded();
        return _cache.GetValueOrDefault(id);
    }

    public void Add(BookCopy item)
    {
        ArgumentNullException.ThrowIfNull(item);
        EnsureLoaded();
        if (_cache.ContainsKey(item.Id))
            throw new DomainException($"Запис з id={item.Id} уже існує.");
        _cache.Add(item.Id, item);
        Flush();
    }

    public void Update(BookCopy item)
    {
        ArgumentNullException.ThrowIfNull(item);
        EnsureLoaded();
        _cache[item.Id] = item;
        Flush();
    }

    public bool Remove(string id)
    {
        EnsureLoaded();
        if (!_cache.Remove(id)) return false;
        Flush();
        return true;
    }
}
