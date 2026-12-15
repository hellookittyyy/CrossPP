using Core.Abstractions;
using Core.Domain;

namespace Core.Storage;

/// <summary>
/// Сховище каталогу в пам'яті. В Api зареєстроване як Singleton, тобто один екземпляр
/// обслуговує одночасні HTTP-запити, тому всі операції виконуються під lock:
/// перевірка унікальності ISBN і запис мають бути однією атомарною дією
/// (ConcurrentDictionary тут не допоміг би — він не захищає «перевірити ISBN, потім додати»).
/// Book незмінний, тож назовні можна віддавати посилання без копіювання.
/// </summary>
public sealed class InMemoryCatalogStore : ICatalogStore
{
    private readonly object _sync = new();   // Core також збирається під net8.0, де ще немає System.Threading.Lock
    private readonly Dictionary<string, Book> _byId = new(StringComparer.OrdinalIgnoreCase);

    public InMemoryCatalogStore(IEnumerable<Book>? seed = null)
    {
        foreach (var book in seed ?? [])
            AddCore(book);
    }

    public Task<IReadOnlyList<Book>> ListAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        lock (_sync)
            return Task.FromResult<IReadOnlyList<Book>>(_byId.Values.ToList());
    }

    public Task<Book?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        lock (_sync)
            return Task.FromResult(_byId.GetValueOrDefault(id));
    }

    public Task AddAsync(Book book, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(book);
        ct.ThrowIfCancellationRequested();
        lock (_sync)
            AddCore(book);
        return Task.CompletedTask;
    }

    public Task<bool> UpdateAsync(Book book, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(book);
        ct.ThrowIfCancellationRequested();
        lock (_sync)
        {
            if (!_byId.ContainsKey(book.Id)) return Task.FromResult(false);
            EnsureIsbnFree(book.Isbn, exceptId: book.Id);
            _byId[book.Id] = book;
            return Task.FromResult(true);
        }
    }

    public Task<bool> RemoveAsync(string id, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        lock (_sync)
            return Task.FromResult(_byId.Remove(id));
    }

    private void AddCore(Book book)
    {
        if (_byId.ContainsKey(book.Id))
            throw new DomainException($"Книга з id={book.Id} уже існує.");
        EnsureIsbnFree(book.Isbn, exceptId: null);
        _byId.Add(book.Id, book);
    }

    private void EnsureIsbnFree(string isbn, string? exceptId)
    {
        var owner = _byId.Values.FirstOrDefault(b =>
            string.Equals(b.Isbn, isbn, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(b.Id, exceptId, StringComparison.OrdinalIgnoreCase));
        if (owner is not null)
            throw new DomainException($"Книга з ISBN {isbn} уже є в каталозі (id={owner.Id}).");
    }
}
