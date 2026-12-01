using Core.Domain;

namespace Core.Abstractions;

/// <summary>Асинхронний контракт імпорту каталогу видань: увесь файл одним списком.</summary>
public interface ICatalogImporter
{
    Task<IReadOnlyList<BookCopy>> LoadAsync(string path, CancellationToken ct = default);
}

/// <summary>Потоковий імпорт (додаткове завдання 1): записи віддаються по одному, без буферизації всього файлу.</summary>
public interface ICatalogStreamImporter
{
    IAsyncEnumerable<BookCopy> StreamAsync(string path, CancellationToken ct = default);
}
