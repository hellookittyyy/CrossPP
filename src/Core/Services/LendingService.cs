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

    // єдине місце підняття події; викликається лише після успішної зміни стану
    private void OnChanged(BookCopy copy, LibraryChangeKind kind, int delta,
                           string? readerId = null, DateOnly? dueDate = null)
    {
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
        OnChanged(copy, LibraryChangeKind.BookAdded, +1);   // після зміни, не до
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
            ?? throw new InvalidOperationException($"Немає запису з id={id}.");
        copy.Issue();          // якщо інваріант кине виняток — події не буде
        _store.Update(copy);
        OnChanged(copy, LibraryChangeKind.CopyIssued, -1, readerId.Trim(), dueDate);
    }

    public void ReturnCopy(string id)
    {
        var copy = _store.GetById(id)
            ?? throw new InvalidOperationException($"Немає запису з id={id}.");
        copy.Return();         // якщо інваріант кине виняток — події не буде
        _store.Update(copy);
        OnChanged(copy, LibraryChangeKind.CopyReturned, +1);
    }

    public IReadOnlyList<BookCopy> All() => _store.List();
    public BookCopy? Find(string id) => _store.GetById(id);

    // поруч із Find(string id): тут критерій задає той, хто викликає
    public IReadOnlyList<BookCopy> FindAll(Func<BookCopy, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return _store.List().Where(predicate).ToList();
    }
}
