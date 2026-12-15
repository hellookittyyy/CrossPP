namespace Core.Domain;

/// <summary>
/// Видання в каталозі бібліотеки (варіант «Бібліотека», ЛР10): isbn, title, author, year, copies.
/// На відміну від <see cref="BookCopy"/> (один фізичний примірник), Book описує позицію каталогу
/// і кількість її примірників. Усі властивості get-only: PUT створює новий валідний екземпляр
/// з тим самим Id, а не мутує наявний.
/// </summary>
public sealed class Book
{
    public const int IsbnMaxLength = 20;
    public const int TitleMaxLength = 200;
    public const int AuthorMaxLength = 100;
    public const int MinYear = BookCopy.MinYear;
    public const int MaxCopies = 10_000;

    public string Id { get; }
    public string Isbn { get; }
    public string Title { get; }
    public string Author { get; }
    public int Year { get; }
    public int Copies { get; }

    private Book(string id, string isbn, string title, string author, int year, int copies)
    {
        Id = id;
        Isbn = isbn;
        Title = title;
        Author = author;
        Year = year;
        Copies = copies;
    }

    /// <summary>
    /// Фабрика з інваріантами. Порушення → ArgumentException / ArgumentOutOfRangeException:
    /// Api перевіряє вхідний DTO раніше, тож сюди доходять лише вже валідні дані,
    /// але доменна модель не покладається на те, що її викликає саме Api.
    /// </summary>
    public static Book Create(string id, string isbn, string title, string author, int year, int copies)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Ідентифікатор книги обов'язковий", nameof(id));
        if (string.IsNullOrWhiteSpace(isbn) || isbn.Trim().Length > IsbnMaxLength)
            throw new ArgumentException($"ISBN обов'язковий, до {IsbnMaxLength} символів", nameof(isbn));
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > TitleMaxLength)
            throw new ArgumentException($"Назва обов'язкова, до {TitleMaxLength} символів", nameof(title));
        if (string.IsNullOrWhiteSpace(author) || author.Trim().Length > AuthorMaxLength)
            throw new ArgumentException($"Автор обов'язковий, до {AuthorMaxLength} символів", nameof(author));
        if (year < MinYear || year > DateTime.Today.Year)
            throw new ArgumentOutOfRangeException(nameof(year), year,
                $"Рік видання має бути в межах {MinYear}–{DateTime.Today.Year}");
        if (copies is < 0 or > MaxCopies)
            throw new ArgumentOutOfRangeException(nameof(copies), copies,
                $"Кількість примірників має бути в межах 0–{MaxCopies}");

        return new Book(id.Trim(), NormalizeIsbn(isbn), title.Trim(), author.Trim(), year, copies);
    }

    /// <summary>Той самий запис ISBN, що й у BookCopy: без пробілів по краях, у верхньому регістрі (X).</summary>
    public static string NormalizeIsbn(string isbn) => isbn.Trim().ToUpperInvariant();

    public override string ToString() => $"{Id} [{Isbn}] «{Title}», {Author}, {Year} — {Copies} прим.";
}
