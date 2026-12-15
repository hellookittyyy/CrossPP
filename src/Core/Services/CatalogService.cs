using Core.Abstractions;
using Core.Domain;

namespace Core.Services;

/// <summary>Сторінка результату: елементи поточної сторінки і загальна кількість після фільтрації.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

/// <summary>
/// Пошук у каталозі: фільтр за автором (варіант «Бібліотека»: GET /api/books?author=...),
/// повнотекстовий search за назвою / автором / ISBN і пагінація.
/// Сервіс не знає про HTTP — Api лише перекладає рядок запиту в аргументи.
/// </summary>
public sealed class CatalogService(ICatalogStore store)
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    private readonly ICatalogStore _store = store ?? throw new ArgumentNullException(nameof(store));

    public async Task<PagedResult<Book>> SearchAsync(string? author = null, string? search = null,
                                                     int page = 1, int pageSize = DefaultPageSize,
                                                     CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(page, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(pageSize, MaxPageSize);

        IEnumerable<Book> query = await _store.ListAsync(ct);

        if (!string.IsNullOrWhiteSpace(author))
        {
            var a = author.Trim();
            query = query.Where(b => b.Author.Contains(a, StringComparison.CurrentCultureIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(b =>
                b.Title.Contains(s, StringComparison.CurrentCultureIgnoreCase) ||
                b.Author.Contains(s, StringComparison.CurrentCultureIgnoreCase) ||
                b.Isbn.Contains(s, StringComparison.OrdinalIgnoreCase));
        }

        // стабільний порядок, інакше сторінки «пливуть» між запитами
        var filtered = query
            .OrderBy(b => b.Title, StringComparer.CurrentCulture)
            .ThenBy(b => b.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var items = filtered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return new PagedResult<Book>(items, filtered.Count, page, pageSize);
    }
}
