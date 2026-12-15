using Core.Domain;

namespace Core.Abstractions;

public interface ICatalogStore
{
    Task<IReadOnlyList<Book>> ListAsync(CancellationToken ct = default);

    Task<Book?> GetByIdAsync(string id, CancellationToken ct = default);

    Task AddAsync(Book book, CancellationToken ct = default);

    Task<bool> UpdateAsync(Book book, CancellationToken ct = default);

    Task<bool> RemoveAsync(string id, CancellationToken ct = default);
}
