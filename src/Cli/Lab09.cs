using Cli.Configuration;
using Cli.Logging;
using Core;
using Core.Domain;
using Core.Services;
using Core.Storage;

namespace Cli;

/// <summary>
/// Команди лабораторної 9. Сховище — FileBookStore за шляхом із конфігурації;
/// експорт/імпорт — CatalogJson (ті самі JsonSerializerOptions, атомарний запис).
/// </summary>
public static class Lab09
{
    public const string EditionsFileName = "editions-summary.json";

    // config — ефективні значення ключів і джерело кожного (секрет — лише факт наявності)
    public static int ShowConfig(AppSettings s)
    {
        Console.WriteLine($"Профіль        : {s.EnvironmentName} (змінна {AppConfig.EnvironmentVariable})");
        Console.WriteLine($"Каталог збірки : {AppContext.BaseDirectory}");
        Console.WriteLine($"Поточний cwd   : {Environment.CurrentDirectory}");
        Console.WriteLine($"Файл даних     : {s.DataFile}");
        Console.WriteLine(s.ApiKeyStatus);
        Console.WriteLine();
        Console.WriteLine($"  {"Ключ",-24} {"Значення",-22} Джерело");
        Console.WriteLine($"  {new string('-', 24)} {new string('-', 22)} {new string('-', 30)}");
        foreach (var key in AppConfig.Keys)
        {
            string? raw = s.Config[key];
            string value = key == AppConfig.ApiKeyKey
                ? (string.IsNullOrEmpty(raw) ? "—" : $"*** ({raw.Length} симв.)")
                : raw ?? "—";
            string source = raw is null ? "—" : AppConfig.SourceOf(s.Config, key);
            if (key == "Storage:DataPath" && s.DataPathOverride is not null)
            {
                value = s.DataPathOverride;
                source = AppConfig.DataPathVariable;
            }
            Console.WriteLine($"  {key,-24} {value,-22} {source}");
        }
        return 0;
    }

    // export [шлях] — уся колекція у JSON (типово — у файл даних із конфігурації)
    public static int Export(AppSettings s, ConsoleLog log, string[] args) => Safe(log, () =>
    {
        PrintHeader(s);
        var service = OpenCatalog(s, log, seedIfEmpty: true);
        string target = TargetPath(args) ?? s.DataFile;
        int count = CatalogJson.Export(service.All(), target);
        log.Debug($"Атомарний запис: {target}.tmp → {Path.GetFileName(target)}");
        Console.WriteLine($"Експортовано {count} {Records(count)}{(SamePath(target, s.DataFile) ? "" : $" у {target}")}.");
        return 0;
    });

    // export-editions [шлях] — варіант «Бібліотека»: isbn, title, author, year, copies
    public static int ExportEditions(AppSettings s, ConsoleLog log, string[] args) => Safe(log, () =>
    {
        PrintHeader(s);
        var service = OpenCatalog(s, log, seedIfEmpty: true);
        string target = TargetPath(args) ?? Path.Combine(Path.GetDirectoryName(s.DataFile)!, EditionsFileName);
        int count = CatalogJson.ExportEditions(service.All(), target);
        Console.WriteLine($"Експортовано видань: {count} ({service.All().Count} примірників) у {target}");
        return 0;
    });

    // import [шлях] [--replace] — колекція з JSON; спершу перевіряються всі записи, потім додаються
    public static int Import(AppSettings s, ConsoleLog log, string[] args) => Safe(log, () =>
    {
        PrintHeader(s);
        string source = TargetPath(args) is { } p ? StoreFactory.ResolveInput(p) : StoreFactory.Sample("editions.json");
        Console.WriteLine($"Джерело    : {source}");
        IReadOnlyList<BookCopy> items = CatalogJson.Read(source);   // StorageException / DomainException — до змін у сховищі

        var service = OpenCatalog(s, log, seedIfEmpty: false);
        if (args.Contains("--replace"))
        {
            int removed = service.All().Count(c => service.RemoveCopy(c.Id));
            Console.WriteLine($"Режим --replace: видалено {removed} {Records(removed)}");
        }
        int added = service.ImportCollection(items);
        Console.WriteLine($"Імпортовано {added} з {items.Count} {Records(items.Count)}" +
                          (added < items.Count ? $" (пропущено наявних id: {items.Count - added})" : "") + ".");
        Console.WriteLine($"Примірників у сховищі: {service.All().Count}");
        return 0;
    });

    // issue <id> <читач> — термін повернення = сьогодні + Library:LoanDays
    public static int Issue(AppSettings s, ConsoleLog log, string[] args) => Safe(log, () =>
    {
        string[] pos = Positional(args);
        if (pos.Length < 3) { Console.WriteLine("Використання: issue <id примірника> <id читача>"); return 2; }
        var service = OpenCatalog(s, log, seedIfEmpty: true);
        var due = DateOnly.FromDateTime(DateTime.Today).AddDays(s.Options.Library.LoanDays);
        service.IssueCopy(pos[1], pos[2], due);
        Console.WriteLine($"Видано: {service.Find(pos[1])}");
        Console.WriteLine($"Повернути до {due:yyyy-MM-dd} (Library:LoanDays = {s.Options.Library.LoanDays})");
        return 0;
    });

    public static int Return(AppSettings s, ConsoleLog log, string[] args) => Safe(log, () =>
    {
        string[] pos = Positional(args);
        if (pos.Length < 2) { Console.WriteLine("Використання: return <id примірника>"); return 2; }
        var service = OpenCatalog(s, log, seedIfEmpty: true);
        service.ReturnCopy(pos[1]);
        Console.WriteLine($"Повернено: {service.Find(pos[1])}");
        return 0;
    });

    private static void PrintHeader(AppSettings s)
    {
        Console.WriteLine($"Файл даних : {s.DataFile}");
        Console.WriteLine(s.ApiKeyStatus);
    }

    private static LendingService OpenCatalog(AppSettings s, ConsoleLog log, bool seedIfEmpty)
    {
        var store = new FileBookStore(s.DataFile);
        var service = new LendingService(store);
        int existing = service.All().Count;   // тут може вилетіти StorageException, якщо файл зіпсовано
        log.Debug($"FileBookStore: {existing} {Records(existing)} у {store.FilePath}");
        if (existing == 0 && seedIfEmpty)
        {
            int seeded = service.ImportCollection(SampleData.BookCopies());
            log.Info($"Сховище порожнє — засіяно {seeded} зразковими примірниками (SampleData).");
        }
        return service;
    }

    /// <summary>Перетворює очікувані помилки на повідомлення без stack trace.</summary>
    private static int Safe(ConsoleLog log, Func<int> action)
    {
        try
        {
            return action();
        }
        catch (StorageException ex)
        {
            Console.WriteLine($"Файл пошкоджено: {ex.Message}");
            log.Debug($"Причина ({ex.InnerException?.GetType().Name}): {ex.InnerException?.Message}");
            return 4;
        }
        catch (DomainException ex)
        {
            Console.WriteLine($"Дані відхилено: {ex.Message}");
            return 3;
        }
        catch (FileNotFoundException ex)
        {
            Console.WriteLine($"Файл не знайдено: {ex.FileName ?? ex.Message}");
            return 1;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"Помилка доступу до файлу: {ex.Message}");
            return 5;
        }
    }

    private static string[] Positional(string[] args) => Array.FindAll(args, a => !a.StartsWith("--", StringComparison.Ordinal));

    private static string? TargetPath(string[] args)
    {
        string[] pos = Positional(args);
        return pos.Length > 1 ? Path.GetFullPath(pos[1]) : null;
    }

    private static bool SamePath(string a, string b) =>
        string.Equals(Path.GetFullPath(a), Path.GetFullPath(b),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    /// <summary>1 запис, 2–4 записи, 5+ записів (11–14 — записів).</summary>
    public static string Records(int n) => (n % 100, n % 10) switch
    {
        ( >= 11 and <= 14, _) => "записів",
        (_, 1) => "запис",
        (_, >= 2 and <= 4) => "записи",
        _ => "записів"
    };
}
