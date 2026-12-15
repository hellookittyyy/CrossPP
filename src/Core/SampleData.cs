using Core.Domain;

namespace Core;

public static class SampleData
{
    public static IReadOnlyList<BookCopy> BookCopies() =>
    [
        Copy("C-001", "978-966-97166-0-2", "Кобзар", "Тарас Шевченко", "Поезія", 1840, issued: true),
        Copy("C-002", "978-966-10-5766-5", "Тіні забутих предків", "Михайло Коцюбинський", "Повість", 1911),
        Copy("C-003", "978-617-585-113-6", "Тигролови", "Іван Багряний", "Роман", 1944, issued: true),
        Copy("C-004", "978-966-01-0477-4", "Лісова пісня", "Леся Українка", "Драма", 1911, issued: true),
        Copy("C-005", "978-617-679-280-1", "Маруся Чурай", "Ліна Костенко", "Поезія", 1979),
        Copy("C-006", "978-966-03-9296-0", "Собор", "Олесь Гончар", "Роман", 1968),
        Copy("C-007", "978-966-578-226-0", "Місто", "Валер'ян Підмогильний", "Роман", 1928, issued: true),
        Copy("C-008", "978-617-585-044-3", "Захар Беркут", "Іван Франко", "Повість", 1883),
        Copy("C-009", "978-617-664-009-6", "Intermezzo", "Михайло Коцюбинський", "Повість", 1908),
        Copy("C-010", "978-966-14-9251-5", "Чорна рада", "Пантелеймон Куліш", "Роман", 1857),
        Copy("C-011", "978-617-585-174-7", "Хіба ревуть воли, як ясла повні?", "Панас Мирний", "Роман", 1880, issued: true),
        Copy("C-012", "978-966-580-290-6", "Енеїда", "Іван Котляревський", "Поезія", 1798),
        Copy("C-013", "978-617-585-050-4", "Кайдашева сім'я", "Іван Нечуй-Левицький", "Повість", 1879),
        Copy("C-014", "978-966-03-7978-7", "Я (Романтика)", "Микола Хвильовий", "Повість", 1924),
        Copy("C-015", "978-617-585-135-8", "Fata Morgana", "Михайло Коцюбинський", "Повість", 1910),
        Copy("C-016", "978-966-672-564-4", "Тореадори з Васюківки", "Всеволод Нестайко", "Повість", 1973),
        Copy("C-017", "978-966-97166-0-2", "Кобзар", "Тарас Шевченко", "Поезія", 1840),
        Copy("C-018", "978-966-97166-0-2", "Кобзар", "Тарас Шевченко", "Поезія", 1840),
        Copy("C-019", "978-966-01-0477-4", "Лісова пісня", "Леся Українка", "Драма", 1911, issued: true),
        Copy("C-020", "978-966-03-9296-0", "Собор", "Олесь Гончар", "Роман", 1968, issued: true),
    ];

    public static IReadOnlyList<Loan> Loans(DateTime? today = null)
    {
        DateTime t = (today ?? DateTime.Today).Date;
        return
        [
            Closed("L-001", "C-002", "R-001", t.AddDays(-120), t.AddDays(-110)),
            Closed("L-002", "C-005", "R-002", t.AddDays(-115), t.AddDays(-100)),
            Closed("L-003", "C-008", "R-003", t.AddDays(-100), t.AddDays(-95)),
            Closed("L-004", "C-001", "R-002", t.AddDays(-90), t.AddDays(-80)),
            Closed("L-005", "C-009", "R-001", t.AddDays(-85), t.AddDays(-70)),
            Closed("L-006", "C-012", "R-004", t.AddDays(-80), t.AddDays(-75)),
            Closed("L-007", "C-006", "R-003", t.AddDays(-70), t.AddDays(-60)),
            Closed("L-008", "C-015", "R-006", t.AddDays(-60), t.AddDays(-50)),
            Closed("L-009", "C-002", "R-002", t.AddDays(-50), t.AddDays(-40)),
            Closed("L-010", "C-013", "R-003", t.AddDays(-45), t.AddDays(-30)),
            Closed("L-018", "C-016", "R-007", t.AddDays(-40), t.AddDays(-35)),
            Loan.Open("L-011", "C-001", "R-001", t.AddDays(-20), t.AddDays(-6)),
            Loan.Open("L-012", "C-003", "R-002", t.AddDays(-10), t.AddDays(4)),
            Loan.Open("L-013", "C-004", "R-001", t.AddDays(-30), t.AddDays(-16)),
            Loan.Open("L-014", "C-007", "R-003", t.AddDays(-5), t.AddDays(9)),
            Loan.Open("L-015", "C-011", "R-004", t.AddDays(-18), t.AddDays(-4)),
            Loan.Open("L-016", "C-019", "R-002", t.AddDays(-3), t.AddDays(11)),
            Loan.Open("L-017", "C-020", "R-005", t.AddDays(-12), t.AddDays(2)),
        ];
    }

    /// <summary>
    /// Початковий каталог видань для Api (ЛР10): ті самі книги, що й у <see cref="BookCopies"/>,
    /// згруповані за ISBN; Copies — кількість примірників. Id стабільні (b-001…), щоб їх можна
    /// було використовувати в Api.http і README.
    /// </summary>
    public static IReadOnlyList<Book> Books() =>
        BookCopies()
            .GroupBy(c => c.Isbn)
            .Select(g => (First: g.First(), Copies: g.Count()))
            .OrderBy(x => x.First.Id, StringComparer.Ordinal)
            .Select((x, i) => Book.Create($"b-{i + 1:D3}", x.First.Isbn, x.First.Title!,
                                          x.First.Author!, x.First.Year!.Value, x.Copies))
            .ToList();

    public static IReadOnlyList<BookCopy> Generate(int count, int seed = 7)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        string[] genres = ["Роман", "Повість", "Поезія", "Драма"];
        var random = new Random(seed);
        var result = new List<BookCopy>(count);
        int editions = Math.Max(1, count / 4);
        for (int i = 0; i < count; i++)
        {
            int edition = random.Next(editions);
            result.Add(BookCopy.Create(
                id: $"G-{i:D6}",
                isbn: $"978-0-{edition:D6}",
                isIssued: random.Next(10) < 3,
                title: $"Видання {edition}",
                genre: genres[edition % genres.Length],
                year: 1800 + edition % 220));
        }
        return result;
    }

    private static BookCopy Copy(string id, string isbn, string title, string author,
                                 string genre, int year, bool issued = false) =>
        BookCopy.Create(id, isbn, issued, title, author, genre, year);

    private static Loan Closed(string id, string copyId, string readerId,
                               DateTime issuedOn, DateTime returnedOn)
    {
        var loan = Loan.Open(id, copyId, readerId, issuedOn);
        loan.Close(returnedOn);
        return loan;
    }
}
