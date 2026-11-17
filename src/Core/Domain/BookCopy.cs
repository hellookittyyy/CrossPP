using Core.Dto;

namespace Core.Domain;

public sealed class BookCopy
{
    public string Id { get; }
    public string Isbn { get; }
    public string? Title { get; }
    public string? Author { get; }
    public string? Genre { get; }
    public int? Year { get; }
    public bool IsIssued { get; private set; }

    public const int MinYear = 1450;

    private BookCopy(string id, string isbn, string? title, string? author,
                     string? genre, int? year, bool isIssued)
    {
        Id = id;
        Isbn = isbn;
        Title = title;
        Author = author;
        Genre = genre;
        Year = year;
        IsIssued = isIssued;
    }

    public static BookCopy Create(string id, string isbn, bool isIssued = false,
                                  string? title = null, string? author = null,
                                  string? genre = null, int? year = null)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Ідентифікатор примірника обов'язковий", nameof(id));
        if (string.IsNullOrWhiteSpace(isbn))
            throw new ArgumentException("ISBN не може бути порожнім", nameof(isbn));
        if (year is { } y && (y < MinYear || y > DateTime.Today.Year))
            throw new ArgumentOutOfRangeException(nameof(year), year,
                $"Рік видання має бути в межах {MinYear}–{DateTime.Today.Year}");

        return new BookCopy(id.Trim(), isbn.Trim().ToUpperInvariant(),
                            Normalize(title), Normalize(author), Normalize(genre), year, isIssued);
    }

    public void Issue()
    {
        if (IsIssued)
            throw new InvalidOperationException(
                $"Примірник {Id} вже виданий, повторна видача неможлива");

        IsIssued = true;
    }

    public void Return()
    {
        if (!IsIssued)
            throw new InvalidOperationException(
                $"Примірник {Id} не виданий, повернення неможливе");

        IsIssued = false;
    }

    public BookCopyDto ToDto() => new(Id, Isbn, IsIssued, Title, Author, Genre, Year);

    public static BookCopy FromDto(BookCopyDto dto) =>
        Create(dto.Id, dto.Isbn, dto.IsIssued, dto.Title, dto.Author, dto.Genre, dto.Year);

    public override string ToString()
    {
        string edition = Title is null ? "" : $" «{Title}»{(Author is null ? "" : $", {Author}")}";
        return $"{Id} [{Isbn}]{edition} — {(IsIssued ? "видано" : "в наявності")}";
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
