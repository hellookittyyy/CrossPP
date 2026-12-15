using Core.Domain;

namespace Core.Abstractions;

public interface ICatalogImporter
{
    Task<IReadOnlyList<BookCopy>> LoadAsync(string path, CancellationToken ct = default);
}

public interface ICatalogStreamImporter
{
    IAsyncEnumerable<BookCopy> StreamAsync(string path, CancellationToken ct = default);
}
