namespace Core.Dto;

/// <summary>Видання для експорту варіанта «Бібліотека»: isbn, title, author, year, copies.</summary>
public sealed record EditionDto(
    string Isbn,
    string Title,
    string? Author,
    int? Year,
    int Copies,
    int Available);
