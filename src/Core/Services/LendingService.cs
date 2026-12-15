using Core.Abstractions;
using Core.Domain;
using Core.Events;

namespace Core.Services;
public sealed class LendingService(IBookStore store, INotificationSink? sink = null)
{
    private readonly IBookStore _store = store
        ?? throw new ArgumentNullException(nameof(store));
    private readonly INotificationSink? _sink = sink;

    public event EventHandler<LibraryChangedEventArgs>? Changed;

    private void OnChanged(BookCopy copy, LibraryChangeKind kind, int delta,
                           string? readerId = null, DateOnly? dueDate = null)
    {
        if (Changed is null && _sink is null) return;   // немає підписників — не рахуємо AvailableCount (важливо для великого імпорту)
        var args = new LibraryChangedEventArgs(copy.Id, copy.Isbn, kind, delta,
                                               AvailableCount(copy.Isbn), readerId, dueDate);
        Changed?.Invoke(this, args);
        _sink?.Notify(args);
    }

    private int AvailableCount(string isbn) =>
        _store.List().Count(c => !c.IsIssued && c.Isbn == isbn);

    public BookCopy AddBook(string isbn, string? title = null, string? author = null, string? id = null)
    {
        string copyId = string.IsNullOrWhiteSpace(id) ? Guid.NewGuid().ToString("N")[..8] : id.Trim();
        var copy = BookCopy.Create(copyId, isbn, title: title, author: author);
        _store.Add(copy);
        OnChanged(copy, LibraryChangeKind.BookAdded, +1);
        return copy;
    }

    public bool RemoveCopy(string id)
    {
        var copy = _store.GetById(id);
        if (copy is null || !_store.Remove(id)) return false;
        OnChanged(copy, LibraryChangeKind.CopyRemoved, copy.IsIssued ? 0 : -1);
        return true;
    }

    public void IssueCopy(string id, string readerId, DateOnly dueDate)
    {
        if (string.IsNullOrWhiteSpace(readerId))
            throw new ArgumentException("Ідентифікатор читача обов'язковий", nameof(readerId));
        if (dueDate <= DateOnly.FromDateTime(DateTime.Today))
            throw new ArgumentOutOfRangeException(nameof(dueDate),
                $"Термін повернення {dueDate:yyyy-MM-dd} має бути пізніше сьогоднішньої дати");

        var copy = _store.GetById(id)
            ?? throw new DomainException($"Немає запису з id={id}.");
        copy.Issue();
        _store.Update(copy);
        OnChanged(copy, LibraryChangeKind.CopyIssued, -1, readerId.Trim(), dueDate);
    }

    public void ReturnCopy(string id)
    {
        var copy = _store.GetById(id)
            ?? throw new DomainException($"Немає запису з id={id}.");
        copy.Return();
        _store.Update(copy);
        OnChanged(copy, LibraryChangeKind.CopyReturned, +1);
    }

    // ---- Лабораторна 8: асинхронний імпорт каталогу видань ----

    public Task<int> ImportAsync(ICatalogImporter importer, string path, CancellationToken ct = default) =>
        ImportAsync(importer, path, progress: null, ct);

    public async Task<int> ImportAsync(ICatalogImporter importer, string path,
                                       IProgress<int>? progress, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(importer);
        ct.ThrowIfCancellationRequested();

        var items = await importer.LoadAsync(path, ct);
        var added = 0;
        var lastPercent = -1;
        for (var i = 0; i < items.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            if (TryAddImported(items[i])) added++;

            int percent = (int)((i + 1L) * 100 / items.Count);
            if (percent != lastPercent) progress?.Report(lastPercent = percent);
        }
        if (items.Count == 0) progress?.Report(100);
        return added;
    }

    /// <summary>
    /// Додаткове завдання 1: потоковий імпорт через await foreach. Кожен запис додається
    /// одразу після прочитання, тому при скасуванні чи зіпсованому записі вже додані лишаються.
    /// </summary>
    public async Task<int> ImportStreamAsync(IAsyncEnumerable<BookCopy> source, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ct.ThrowIfCancellationRequested();

        var added = 0;
        await foreach (var item in source.WithCancellation(ct))
        {
            ct.ThrowIfCancellationRequested();
            if (TryAddImported(item)) added++;
        }
        return added;
    }

    // ---- Лабораторна 9: імпорт усієї колекції з JSON (синхронно, той самий IBookStore) ----

    /// <summary>
    /// Додає вже перевірену колекцію (CatalogJson.Read валідує всі записи до першого Add).
    /// Наявні id пропускаються — повторний імпорт того самого файлу нічого не дублює.
    /// </summary>
    public int ImportCollection(IEnumerable<BookCopy> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var added = 0;
        foreach (var item in items)
            if (TryAddImported(item)) added++;
        return added;
    }

    private bool TryAddImported(BookCopy item)
    {
        if (_store.GetById(item.Id) is not null) return false;   // ідемпотентність імпорту
        _store.Add(item);
        OnChanged(item, LibraryChangeKind.BookAdded, item.IsIssued ? 0 : +1);
        return true;
    }

    public IReadOnlyList<BookCopy> All() => _store.List();
    public BookCopy? Find(string id) => _store.GetById(id);
    public IReadOnlyList<BookCopy> FindAll(Func<BookCopy, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return _store.List().Where(predicate).ToList();
    }
}
