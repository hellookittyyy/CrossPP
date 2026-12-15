using System.Text.Encodings.Web;
using System.Text.Json;
using Core.Domain;
using Core.Dto;

namespace Core.Storage;

/// <summary>
/// Єдиний формат JSON-файлів колекції: сховище, експорт та імпорт користуються
/// тими самими JsonSerializerOptions, тож те, що записано, гарантовано читається назад.
/// </summary>
public static class CatalogJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,   // запис: "isbn", "isIssued"
        PropertyNameCaseInsensitive = true,                  // читання: і "isbn", і старе "Isbn" (файли ЛР5)
        // кирилиця лишається кирилицею, а не Ц; файл не вбудовується в HTML, тож це безпечно
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>Атомарний запис: спершу .tmp поруч, потім File.Move з заміною.</summary>
    public static void WriteAtomic<T>(string path, T value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        var tmp = full + ".tmp";
        try
        {
            File.WriteAllText(tmp, JsonSerializer.Serialize(value, Options));
            File.Move(tmp, full, overwrite: true);
        }
        catch
        {
            if (File.Exists(tmp)) File.Delete(tmp);   // не лишаємо сміття, старий файл цілий
            throw;
        }
    }

    /// <summary>Експорт усієї колекції примірників (формат BookCopyDto).</summary>
    public static int Export(IEnumerable<BookCopy> copies, string path)
    {
        var dtos = copies.Select(c => c.ToDto()).ToList();
        WriteAtomic(path, dtos);
        return dtos.Count;
    }

    /// <summary>
    /// Експорт у форматі варіанта «Бібліотека»: видання (isbn, title, author, year, copies)
    /// — примірники згруповані за ISBN.
    /// </summary>
    public static int ExportEditions(IEnumerable<BookCopy> copies, string path)
    {
        var editions = ToEditions(copies);
        WriteAtomic(path, editions);
        return editions.Count;
    }

    public static IReadOnlyList<EditionDto> ToEditions(IEnumerable<BookCopy> copies) =>
        copies.GroupBy(c => c.Isbn)
              .Select(g => new EditionDto(
                  g.Key,
                  g.Select(c => c.Title).FirstOrDefault(t => t is not null) ?? "",
                  g.Select(c => c.Author).FirstOrDefault(a => a is not null),
                  g.Select(c => c.Year).FirstOrDefault(y => y is not null),
                  g.Count(),
                  g.Count(c => !c.IsIssued)))
              .OrderBy(e => e.Title, StringComparer.CurrentCulture)
              .ToList();

    /// <summary>
    /// Читає колекцію з файлу і повторно перевіряє інваріанти кожного запису.
    /// Зіпсований JSON → StorageException (з рядком і позицією), порушене правило → DomainException.
    /// Відсутній файл → FileNotFoundException.
    /// </summary>
    public static IReadOnlyList<BookCopy> Read(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var full = Path.GetFullPath(path);

        List<BookCopyDto?>? dtos;
        try
        {
            dtos = JsonSerializer.Deserialize<List<BookCopyDto?>>(File.ReadAllText(full), Options);
        }
        catch (JsonException ex)
        {
            throw new StorageException(
                $"Файл {Path.GetFileName(full)} не є коректним JSON-масивом примірників " +
                $"(рядок {ex.LineNumber + 1}, позиція {ex.BytePositionInLine}).", ex);
        }

        if (dtos is null) return [];
        var result = new List<BookCopy>(dtos.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < dtos.Count; i++)
        {
            var copy = ToDomain(dtos[i], i + 1, Path.GetFileName(full));
            if (!seen.Add(copy.Id))
                throw new DomainException($"{Path.GetFileName(full)}, запис {i + 1}: id {copy.Id} повторюється.");
            result.Add(copy);
        }
        return result;
    }

    private static BookCopy ToDomain(BookCopyDto? dto, int number, string file)
    {
        if (dto is null)
            throw new DomainException($"{file}, запис {number}: порожній запис (null).");
        try
        {
            return BookCopy.FromDto(dto);   // повторно перевіряє інваріанти
        }
        catch (ArgumentException ex)
        {
            string id = string.IsNullOrWhiteSpace(dto.Id) ? "" : $" (id {dto.Id})";
            throw new DomainException($"{file}, запис {number}{id}: {Describe(ex)}", ex);
        }
    }

    /// <summary>Текст ArgumentException без хвоста « (Parameter 'x')».</summary>
    internal static string Describe(ArgumentException ex)
    {
        string text = ex.Message.Split('\n')[0].TrimEnd();
        return ex.ParamName is { } p ? text.Replace($" (Parameter '{p}')", "") : text;
    }
}
