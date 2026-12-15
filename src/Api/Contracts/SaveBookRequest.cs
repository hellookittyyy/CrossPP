using Core.Domain;

namespace Api.Contracts;
public sealed record SaveBookRequest(string? Isbn, string? Title, string? Author, int? Year, int? Copies)
{
    /// <summary>Викликається лише після успішної валідації, тому `!` тут безпечні.</summary>
    public Book ToDomain(string id) => Book.Create(id, Isbn!, Title!, Author!, Year!.Value, Copies!.Value);
}
