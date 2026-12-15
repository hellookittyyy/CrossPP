using Core.Domain;

namespace Api.Contracts;

/// <summary>
/// Вхідний DTO для POST і PUT: {"isbn","title","author","year","copies"}.
/// Id у тілі немає — його видає сервер (POST) або бере з маршруту (PUT).
/// Поля nullable навмисно: відсутнє поле десеріалізується в null і повертається клієнту
/// як помилка валідації конкретного поля (400), а не «тихий» 0 чи 500.
/// Правила перевірки — у <see cref="Validation.SaveBookRequestValidator"/> (FluentValidation).
/// </summary>
public sealed record SaveBookRequest(string? Isbn, string? Title, string? Author, int? Year, int? Copies)
{
    /// <summary>Викликається лише після успішної валідації, тому `!` тут безпечні.</summary>
    public Book ToDomain(string id) => Book.Create(id, Isbn!, Title!, Author!, Year!.Value, Copies!.Value);
}
