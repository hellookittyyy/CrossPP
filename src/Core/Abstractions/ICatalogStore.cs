using Core.Domain;

namespace Core.Abstractions;

/// <summary>
/// Сховище каталогу видань для HTTP API. Контракт асинхронний (як імпорт з ЛР8) і приймає
/// CancellationToken: на тижні 11 його реалізує EF Core + SQLite, і маршрути Api не зміняться.
/// Ідентифікатори порівнюються без урахування регістру.
/// </summary>
public interface ICatalogStore
{
    Task<IReadOnlyList<Book>> ListAsync(CancellationToken ct = default);

    Task<Book?> GetByIdAsync(string id, CancellationToken ct = default);

    /// <summary>Додає книгу. Той самий Id або ISBN уже є → <see cref="DomainException"/>.</summary>
    Task AddAsync(Book book, CancellationToken ct = default);

    /// <summary>
    /// Повністю замінює книгу з тим самим Id. false — такої книги немає.
    /// ISBN, що вже належить іншій книзі → <see cref="DomainException"/>.
    /// </summary>
    Task<bool> UpdateAsync(Book book, CancellationToken ct = default);

    /// <summary>false — такої книги немає.</summary>
    Task<bool> RemoveAsync(string id, CancellationToken ct = default);
}
