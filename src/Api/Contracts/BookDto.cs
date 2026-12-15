using Core.Domain;

namespace Api.Contracts;

/// <summary>
/// Вихідний DTO — зафіксований HTTP-контракт для curl, Scalar і Blazor-клієнта (тиждень 12).
/// JSON: {"id","isbn","title","author","year","copies"} (camelCase).
/// Доменна сутність <see cref="Book"/> у JSON не потрапляє ніколи.
/// </summary>
public sealed record BookDto(string Id, string Isbn, string Title, string Author, int Year, int Copies);

/// <summary>Сторінка списку: {"items":[...],"total":N,"page":1,"pageSize":20}.</summary>
public sealed record PagedResponse<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

/// <summary>Відповідь /health: {"status":"ok"}.</summary>
public sealed record HealthResponse(string Status);

/// <summary>Мапінг домен → контракт живе в Api: Core не знає про формат HTTP-відповідей.</summary>
public static class BookMapping
{
    public static BookDto ToDto(this Book book) =>
        new(book.Id, book.Isbn, book.Title, book.Author, book.Year, book.Copies);
}
