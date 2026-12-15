using System.Text;
using Cli;
using Cli.Configuration;
using Cli.Import;
using Cli.Logging;
using Cli.Notifications;
using Core;
using Core.Abstractions;
using Core.Domain;
using Core.Dto;
using Core.Events;
using Core.Import;
using Core.Reports;
using Core.Services;
using Core.Storage;

Console.OutputEncoding = Encoding.UTF8;

// Лабораторна 9: конфігурація збирається один раз, у Composition Root
AppSettings settings;
try
{
    settings = AppConfig.Load(args);
}
catch (Exception ex) when (ex is FileNotFoundException or InvalidDataException or FormatException
                               or InvalidOperationException or ConfigurationValidationException
                               or IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine($"Помилка конфігурації: {ex.Message}");
    if (ex.InnerException is { } inner) Console.Error.WriteLine($"  Причина: {inner.Message}");
    return 10;
}
var log = new ConsoleLog(settings.Options.Logging.Level);
log.Debug($"Профіль: {settings.EnvironmentName} (appsettings.{settings.EnvironmentName}.json " +
          $"{(settings.EnvironmentFileFound ? "підключено" : "не знайдено")}), журнал: {log.Minimum}");
if (!settings.EnvironmentFileFound)
    log.Warn($"Файл appsettings.{settings.EnvironmentName}.json відсутній — діють лише базові налаштування.");
log.Debug($"Базовий каталог даних: {settings.BaseDirectory}");
log.Debug($"Файл даних: {settings.DataFile}" +
          (settings.DataPathOverride is null ? "" : $" ({AppConfig.DataPathVariable}={settings.DataPathOverride})"));
log.Debug(settings.ApiKeyStatus);

if (args.Contains("--env")) { PrintEnvironment(); return 0; }
// Лабораторна 8: асинхронний імпорт каталогу (top-level await, Ctrl+C, таймаут)
string? command = args.FirstOrDefault(a => !a.StartsWith("--"));
if (command == "import-catalog")
    return await RunImportAsync(args, settings);

// Лабораторна 9: конфігурація, експорт та імпорт усієї колекції в JSON
switch (command)
{
    case "config": return Lab09.ShowConfig(settings);
    case "export": return Lab09.Export(settings, log, args);
    case "export-editions": return Lab09.ExportEditions(settings, log, args);
    case "import": return Lab09.Import(settings, log, args);
    case "issue": return Lab09.Issue(settings, log, args);
    case "return": return Lab09.Return(settings, log, args);
}

if (args.Contains("--domain"))
{
    RunDomainScenarios();
    return 0;
}

if (args.Contains("--events"))
{
    RunEventScenarios(args, settings);
    return 0;
}

if (args.Contains("--reports") || args.Any(a => a.StartsWith("report", StringComparison.Ordinal)))
    return RunReports(args, settings);

bool mixed = args.Contains("--mixed");
string[] positional = Array.FindAll(args, a => !a.StartsWith("--"));
bool hasDataFile = positional.Length > 0 &&
    (positional[0].EndsWith(".csv", StringComparison.OrdinalIgnoreCase) ||
     positional[0].EndsWith(".json", StringComparison.OrdinalIgnoreCase));

if (mixed || hasDataFile || args.Contains("--import"))
{
    string path = positional.Length > 0
        ? StoreFactory.ResolveInput(positional[0])
        : StoreFactory.Sample(mixed ? "mixed.csv" : "sample.csv");

    if (!File.Exists(path))
    {
        Console.WriteLine($"Файл не знайдено: {path}");
        return 1;
    }

    if (mixed)
    {
        PrintLibrary(LibraryCsvImporter.Load(path));
        return 0;
    }

    ImportResult<BookDto>? result = Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".csv" => BookCsvImporter.Load(path),
        ".json" => BookJsonImporter.Load(path),
        _ => null
    };

    if (result is null)
    {
        Console.WriteLine($"Непідтримуваний формат '{Path.GetExtension(path)}': очікую .csv або .json");
        return 2;
    }

    PrintBooks(result);
    return 0;
}

RunStoreScenarios(args, settings);
return 0;

static int RunReports(string[] args, AppSettings settings)
{
    bool empty = args.Contains("--empty");
    IBookStore store = empty ? new InMemoryBookStore() : StoreFactory.Create(args, settings.DataFile);
    var service = new LendingService(store);
    var today = DateTime.Today;
    IReadOnlyList<Loan> loans = empty ? [] : SampleData.Loans(today);

    var command = args.FirstOrDefault(a => !a.StartsWith("--")) ?? "report-top";

    if (command == "report-all")
    {
        string[] all = ["report-top", "report-overdue", "report-low", "report-editions", "report-groups",
                        "report-groups-query", "report-years", "report-sum", "report-join", "report-demo"];
        foreach (var name in all)
        {
            Console.WriteLine($"> {name}");
            RunReport(name, service, loans, today);
            Console.WriteLine();
        }
        return 0;
    }

    return RunReport(command, service, loans, today) ? 0 : 1;
}

static bool RunReport(string command, LendingService service, IReadOnlyList<Loan> loans, DateTime today)
{
    var items = service.All();
    switch (command)
    {
        case "report-top":
            Console.WriteLine("  Топ-5 читачів за кількістю видач:");
            PrintRows(ReportService.TopReaders(loans, 5),
                r => $"{r.ReaderId,-8} видач: {r.Loans,3}   не повернено: {r.OpenLoans,2}");
            break;
        case "report-overdue":
            Console.WriteLine($"  Прострочені видачі на {today:yyyy-MM-dd}:");
            PrintRows(ReportService.Overdue(loans, today),
                o => $"{o.LoanId,-6} примірник {o.CopyId,-6} читач {o.ReaderId,-6} термін {o.DueDate:yyyy-MM-dd}  прострочено на {o.DaysOverdue,3} дн.");
            break;
        case "report-low":
            Console.WriteLine("  Видання, яких немає на полиці (доступно < 1):");
            PrintStock(ReportService.LowStock(items, 1));
            break;
        case "report-editions":
            Console.WriteLine("  Топ-5 видань за кількістю примірників:");
            PrintStock(ReportService.TopEditions(items, 5));
            break;
        case "report-groups":
            Console.WriteLine("  Фонд за жанрами (метод-синтаксис):");
            PrintGroups(ReportService.ByGenre(items));
            break;
        case "report-groups-query":
            var byQuery = ReportService.ByGenreQuery(items);
            Console.WriteLine("  Фонд за жанрами (синтаксис запитів from … group … into):");
            PrintGroups(byQuery);
            bool same = byQuery.SequenceEqual(ReportService.ByGenre(items));
            Console.WriteLine($"  Збігається з ByGenre (метод-синтаксис): {(same ? "так" : "ні")}");
            break;
        case "report-years":
            Console.WriteLine("  Фонд за століттям видання:");
            PrintGroups(ReportService.ByCentury(items));
            break;
        case "report-sum":
            var t = ReportService.Totals(items);
            Console.WriteLine($"  видань {t.Editions}, примірників {t.Copies}, " +
                              $"середнє на видання {t.AverageCopies:F2}, макс {t.MaxCopies}");
            break;
        case "report-join":
            Console.WriteLine("  Join: відкриті видачі × примірники (хто що тримає):");
            PrintRows(ReportService.OpenLoanDetails(items, loans),
                x => $"{x.LoanId,-6} {x.ReaderId,-6} {x.CopyId,-6} {Fit(x.Title, 34),-34} {x.IssuedOn:yyyy-MM-dd} → {x.DueDate:yyyy-MM-dd}");
            Console.WriteLine();
            Console.WriteLine("  GroupJoin: примірники × видачі (усі примірники, навіть без видач):");
            PrintRows(ReportService.Circulation(items, loans),
                c => $"{c.CopyId,-6} {Fit(c.Title, 34),-34} видач: {c.Loans,2}   останній читач: {c.LastReader ?? "—"}");
            break;
        case "report-demo":
            RunDeferredDemo(service);
            break;
        case "report-bench":
            const int count = 100_000;
            Console.WriteLine($"  Stopwatch на {count:N0} згенерованих примірниках (найкращий з 5 замірів):");
            foreach (var r in ReportBenchmark.Run(SampleData.Generate(count)))
                Console.WriteLine($"  {r.Variant,-38} {r.Milliseconds,8:F2} мс {r.AllocatedKb,8:N0} КБ   результат: {r.Rows}");
            break;
        default:
            Console.WriteLine("report-top | report-overdue | report-low | report-editions | report-groups | " +
                              "report-groups-query | report-years | report-sum | report-join | report-demo | " +
                              "report-bench | report-all   [--file] [--empty]");
            return false;
    }
    return true;
}

static void RunDeferredDemo(LendingService service)
{
    var source = service.All().ToList();
    var query = ReportService.IssuedIdsQuery(source);
    Console.WriteLine($"  Виданих до змін: {query.Count()}");
    source.Add(BookCopy.Create("tmp00001", "978-0-00-000999-0", isIssued: true, title: "Тимчасовий"));
    Console.WriteLine($"  Виданих після змін: {query.Count()}");
    var snapshot = query.ToList();
    source.Clear();
    Console.WriteLine($"  У знімку лишилось: {snapshot.Count}");
}

static void PrintRows<T>(IReadOnlyList<T> rows, Func<T, string> format)
{
    if (rows.Count == 0)
    {
        Console.WriteLine("    (немає рядків)");
        return;
    }
    foreach (var row in rows)
        Console.WriteLine($"    {format(row)}");
}

static void PrintStock(IReadOnlyList<StockLine> lines) =>
    PrintRows(lines, l => $"{l.Isbn,-18} {Fit(l.Title, 34),-34} примірників: {l.Copies,2}   доступно: {l.Available,2}");

static void PrintGroups(IReadOnlyList<GroupSummary> groups) =>
    PrintRows(groups, g => $"{g.Key,-10} видань: {g.Editions,3}   примірників: {g.Copies,4}   доступно: {g.Available,4}");

static string Fit(string text, int width) =>
    text.Length <= width ? text : string.Concat(text.AsSpan(0, width - 1), "…");

static void RunEventScenarios(string[] args, AppSettings settings)
{
    Console.WriteLine("╔══════════════════════════════════════════════════════════╗");
    Console.WriteLine("║   ЛАБОРАТОРНА 6 — Доменні події, Action/Func, лямбди     ║");
    Console.WriteLine("╚══════════════════════════════════════════════════════════╝");
    Console.WriteLine();

    IBookStore store = StoreFactory.Create(args, settings.DataFile);
    var service = new LendingService(store);
    var today = DateOnly.FromDateTime(DateTime.Today);
    var dueDate = today.AddDays(settings.Options.Library.LoanDays);   // Library:LoanDays

    var logPath = Path.Combine(AppContext.BaseDirectory, "logs", "app.log");
    Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
    int logged = 0;

    Console.WriteLine($"Сховище: {store.GetType().Name}");
    Console.WriteLine($"Журнал подій: {logPath}");
    Console.WriteLine();

    void OnCatalogChanged(object? sender, LibraryChangedEventArgs e)
    {
        var line = ChangeFormatter.Format(e);
        Console.WriteLine($"  {line}");
        try
        {
            File.AppendAllText(logPath, line + Environment.NewLine);
            logged++;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"  [!] Не вдалося записати журнал: {ex.Message}");
        }
    }

    service.Changed += OnCatalogChanged;

    int changes = 0;
    EventHandler<LibraryChangedEventArgs> countChange = (_, _) => changes++;
    service.Changed += countChange;

    Console.WriteLine("=== Операції з активною підпискою (2 підписники) ===");
    Console.WriteLine();
    var created = service.AddBook("978-966-97166-0-2", "Кобзар", "Тарас Шевченко");
    service.IssueCopy(created.Id, "R-001", dueDate);
    service.ReturnCopy(created.Id);
    Console.WriteLine($"  Подій отримано: {changes}");
    Console.WriteLine();

    Console.WriteLine("=== Сценарій відмови (підписка ще активна) ===");
    Console.WriteLine();
    int before = changes;
    TryDo("видача неіснуючого примірника",
        () => service.IssueCopy("NONEXISTENT-999", "R-001", dueDate));
    TryDo("повернення невиданого примірника (інваріант BookCopy)",
        () => service.ReturnCopy(created.Id));
    TryDo("видача без ідентифікатора читача",
        () => service.IssueCopy(created.Id, "  ", dueDate));
    TryDo("термін повернення в минулому",
        () => service.IssueCopy(created.Id, "R-001", today.AddDays(-1)));
    TryDo("додавання примірника з порожнім ISBN",
        () => service.AddBook("   ", "Без ISBN"));
    TryDo("додавання дубліката id",
        () => service.AddBook("978-966-97166-0-2", "Кобзар", id: created.Id));
    Console.WriteLine($"  Подій отримано: {changes} (до відмов було {before} — жодного рядка події)");
    Console.WriteLine();

    Console.WriteLine("=== Відписка через -= ===");
    Console.WriteLine();
    service.Changed -= OnCatalogChanged;
    service.IssueCopy(created.Id, "R-002", dueDate);
    Console.WriteLine($"  Подій отримано: {changes}");
    Console.WriteLine($"  Дані змінились: {service.Find(created.Id)}");
    Console.WriteLine();

    service.Changed -= (_, _) => changes++;
    service.ReturnCopy(created.Id);
    Console.WriteLine($"  Після «-= (_, _) => changes++»: {changes} — лічильник досі підписаний");

    service.Changed -= countChange;
    service.IssueCopy(created.Id, "R-003", dueDate);
    Console.WriteLine($"  Після «-= countChange»:         {changes} — підписників не лишилось");
    Console.WriteLine($"  Дані змінились: {service.Find(created.Id)}");
    Console.WriteLine();

    Console.WriteLine($"=== Рядки, дописані в logs/app.log за цей запуск ({logged}) ===");
    Console.WriteLine();
    foreach (var line in File.ReadLines(logPath).TakeLast(logged))
        Console.WriteLine($"  {line}");
    Console.WriteLine();

    Console.WriteLine("=== Func<BookCopy, bool> там, де потрібне значення ===");
    Console.WriteLine();
    var issuedNow = service.FindAll(c => c.IsIssued);
    Console.WriteLine($"  FindAll(c => c.IsIssued): {issuedNow.Count}");
    foreach (var c in issuedNow)
        Console.WriteLine($"    - {c}");

    Func<BookCopy, bool> availableKotsiubynsky = c => !c.IsIssued && c.Author == "Михайло Коцюбинський";
    var kotsiubynsky = service.FindAll(availableKotsiubynsky);
    Console.WriteLine($"  FindAll(доступні книги Коцюбинського): {kotsiubynsky.Count}");
    foreach (var c in kotsiubynsky)
        Console.WriteLine($"    - {c}");
    Console.WriteLine();

    Console.WriteLine("=== Порядок підписників і виняток у підписнику ===");
    Console.WriteLine();
    var calls = new List<string>();
    var ordered = new LendingService(new InMemoryBookStore());
    ordered.Changed += (_, _) => calls.Add("1-й");
    ordered.Changed += (_, _) => calls.Add("2-й");
    ordered.Changed += (_, _) => calls.Add("3-й");
    ordered.AddBook("978-0-00-000001-0", "Демо");
    Console.WriteLine($"  Порядок виклику: {string.Join(" → ", calls)}");

    calls.Clear();
    var faulty = new LendingService(new InMemoryBookStore());
    faulty.Changed += (_, _) => calls.Add("1-й");
    faulty.Changed += (_, _) => throw new InvalidOperationException("збій у 2-му підписнику");
    faulty.Changed += (_, _) => calls.Add("3-й");
    TryDo("2-й підписник кидає виняток",
        () => faulty.AddBook("978-0-00-000002-7", "Демо 2", id: "D-002"));
    Console.WriteLine($"  Викликано: {string.Join(", ", calls)} — 3-й підписник не отримав подію");
    Console.WriteLine($"  Стан уже змінено (подію піднято після зміни): {faulty.Find("D-002")}");
    Console.WriteLine();

    Console.WriteLine("=== Додаткове 1: INotificationSink через конструктор (ручний DI) ===");
    Console.WriteLine();
    var sinkLog = Path.Combine(AppContext.BaseDirectory, "logs", "sink.log");
    var fileSink = new FileSink(sinkLog);
    var sinkService = new LendingService(
        new InMemoryBookStore(SampleData.BookCopies()),
        new CompositeSink(new ConsoleSink("  [sink] "), fileSink));
    var sinkCopy = sinkService.AddBook("978-966-03-9296-0", "Собор", "Олесь Гончар");
    sinkService.IssueCopy(sinkCopy.Id, "R-010", dueDate);
    sinkService.RemoveCopy("C-006");
    Console.WriteLine($"  Файл приймача: {fileSink.FilePath}");
    Console.WriteLine();

    Console.WriteLine("=== Додаткове 2: Action<string> у методі імпорту ===");
    Console.WriteLine();
    string csvPath = StoreFactory.Sample("sample.csv");
    if (File.Exists(csvPath))
    {
        int skipped = 0;
        var imported = BookCsvImporter.Load(csvPath, reason =>
        {
            skipped++;
            Console.WriteLine($"  ⚠ пропущено {reason}");
        });
        Console.WriteLine($"  Прийнято: {imported.Items.Count}, пропущено (звіт через Action<string>): {skipped}");
    }
    else
    {
        Console.WriteLine($"  Файл не знайдено: {csvPath}");
    }
}

static void RunStoreScenarios(string[] args, AppSettings settings)
{
    Console.WriteLine("╔══════════════════════════════════════════════════════════╗");
    Console.WriteLine("║   ЛАБОРАТОРНА 5 — Сховище + Сервіс: Бібліотека           ║");
    Console.WriteLine("╚══════════════════════════════════════════════════════════╝");
    Console.WriteLine();

    bool useFile = args.Contains("--file");
    string dataPath = settings.DataFile;

    IBookStore store = useFile
        ? new FileBookStore(dataPath)
        : new InMemoryBookStore(SampleData.BookCopies());

    var service = new LendingService(store);
    var dueDate = DateOnly.FromDateTime(DateTime.Today).AddDays(settings.Options.Library.LoanDays);

    Console.WriteLine($"Сховище: {store.GetType().Name}");
    if (useFile)
    {
        Console.WriteLine($"Файл сховища: {dataPath}");
        Console.WriteLine($"Завантажено з диска примірників: {service.All().Count}");
    }
    Console.WriteLine();

    Console.WriteLine("=== Сценарій 1: Додавання, видача та повернення примірника ===");
    Console.WriteLine();

    var created = service.AddBook("978-966-97166-0-2", "Кобзар", "Тарас Шевченко");
    Console.WriteLine($"  [+] Додано новий примірник: {created}");

    service.IssueCopy(created.Id, "R-001", dueDate);
    var issued = service.Find(created.Id);
    Console.WriteLine($"  [→] Після видачі читачу:  {issued}");

    service.ReturnCopy(created.Id);
    var returned = service.Find(created.Id);
    Console.WriteLine($"  [←] Після повернення:     {returned}");
    Console.WriteLine();

    Console.WriteLine($"=== Список примірників у сховищі (усього: {service.All().Count}) ===");
    Console.WriteLine();
    foreach (var p in service.All())
        Console.WriteLine($"  {p.Id,-10} {p.Isbn,-20} {p.Title ?? "—",-34} {(p.IsIssued ? "видано" : "в наявності")}");
    Console.WriteLine();

    Console.WriteLine($"=== Пошук за id={created.Id} ===");
    Console.WriteLine();
    var found = service.Find(created.Id);
    Console.WriteLine(found is not null
        ? $"  [✓] Знайдено: {found}"
        : $"  [✗] Не знайдено запис з id={created.Id}");
    Console.WriteLine();

    Console.WriteLine("=== Сценарій 2: Відмова та обробка помилок ===");
    Console.WriteLine();

    TryDo("Спроба додати дублікат id",
        () => service.AddBook("978-0-00-000001-0", "Дублікат", id: created.Id));

    TryDo("Спроба видачі неіснуючого примірника",
        () => service.IssueCopy("NONEXISTENT-999", "R-001", dueDate));

    TryDo("Спроба повернення неіснуючого примірника",
        () => service.ReturnCopy("NONEXISTENT-999"));

    service.IssueCopy(created.Id, "R-001", dueDate);
    TryDo("Повторна видача вже виданого примірника",
        () => service.IssueCopy(created.Id, "R-002", dueDate));

    service.ReturnCopy(created.Id);

    TryDo("Повернення невиданого примірника",
        () => service.ReturnCopy(created.Id));

    Console.WriteLine();

    Console.WriteLine("=== Додаткові завдання ===");
    Console.WriteLine();

    Console.WriteLine("1. Декоратор CachingBookStore (окреме демо-сховище в пам'яті):");
    var innerStore = new InMemoryBookStore(SampleData.BookCopies());
    var cachingStore = new CachingBookStore(innerStore);
    var cachedService = new LendingService(cachingStore);

    var c1 = cachedService.AddBook("978-0-00-000099-0", "Тестове видання");
    Console.WriteLine($"   • Додано через кешоване сховище: {c1}");
    Console.WriteLine($"   • Примірників у кешованому сховищі: {cachedService.All().Count}");
    Console.WriteLine($"   • Тип сховища: {cachingStore.GetType().Name} (обгортає {innerStore.GetType().Name})");
    Console.WriteLine();

    Console.WriteLine("2. Пошук з предикатом Func<BookCopy, bool> (ISBN починається з '978-966'):");
    var isbn978 = service.FindAll(c => c.Isbn.StartsWith("978-966"));
    Console.WriteLine($"   • Знайдено примірників: {isbn978.Count}");
    foreach (var c in isbn978)
        Console.WriteLine($"     - {c}");
    Console.WriteLine();

    Console.WriteLine("3. Фабрика StoreFactory.Create(args):");
    Console.WriteLine($"   • без --file → {StoreFactory.Create([], dataPath).GetType().Name}");
    Console.WriteLine($"   • з --file   → {StoreFactory.Create(["--file"], dataPath).GetType().Name}");
}

static void TryDo(string title, Action action)
{
    try
    {
        action();
        Console.WriteLine($"  [!] {title}: виняток НЕ спрацював — операція завершилась успішно!");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"  [✓] {title}: перехоплено {ex.GetType().Name} — {ex.Message}");
    }
}

static void RunDomainScenarios()
{
    Console.WriteLine("╔══════════════════════════════════════════════════╗");
    Console.WriteLine("║   ЛАБОРАТОРНА 4 — Доменна модель: Бібліотека    ║");
    Console.WriteLine("╚══════════════════════════════════════════════════╝");
    Console.WriteLine();

    Console.WriteLine("=== Сценарій 1: успіх ===");
    Console.WriteLine();

    BookCopy copy1 = BookCopy.Create("C-001", "978-3-16-148410-0");
    BookCopy copy2 = BookCopy.Create("C-002", "978-0-13-468599-1");
    BookCopy copy3 = BookCopy.Create("C-003", "978-1-23-456789-0");
    Console.WriteLine($"  Створено: {copy1}");
    Console.WriteLine($"  Створено: {copy2}");
    Console.WriteLine($"  Створено: {copy3}");
    Console.WriteLine();

    copy1.Issue();
    Console.WriteLine($"  Після видачі: {copy1}");

    DateTime issuedOn = new(2026, 10, 1);
    Loan loan1 = Loan.Open("L-001", "C-001", "R-001", issuedOn);
    Console.WriteLine($"  {loan1}");

    loan1.AddNote("Читач попросив продовження на тиждень", new DateTime(2026, 10, 5));
    Console.WriteLine($"  Додано нотатку: {loan1.Notes[0]}");
    Console.WriteLine($"  {loan1}");

    loan1.Close(new DateTime(2026, 10, 12));
    copy1.Return();
    Console.WriteLine($"  Після повернення: {loan1}");
    Console.WriteLine($"  Примірник: {copy1}");
    Console.WriteLine();

    Console.WriteLine("  --- ToDto / FromDto ---");
    BookCopyDto copyDto = copy1.ToDto();
    Console.WriteLine($"  BookCopy → DTO: {copyDto}");
    BookCopy restoredCopy = BookCopy.FromDto(copyDto);
    Console.WriteLine($"  DTO → BookCopy: {restoredCopy}");
    Console.WriteLine();

    LoanDto loanDto = loan1.ToDto();
    Console.WriteLine($"  Loan → DTO: Id={loanDto.Id}, Status={loanDto.Status}, Notes={loanDto.Notes.Count}");
    Loan restoredLoan = Loan.FromDto(loanDto);
    Console.WriteLine($"  DTO → Loan: {restoredLoan}");
    Console.WriteLine();

    Console.WriteLine($"  Стан copy1 після всіх операцій: {copy1}");
    Console.WriteLine();

    Console.WriteLine("=== Сценарій 2: порушення інваріантів ===");
    Console.WriteLine();

    TryDo("порожній Id примірника",
        () => BookCopy.Create("", "978-3-16-148410-0"));

    TryDo("порожній ISBN",
        () => BookCopy.Create("C-010", "   "));

    copy2.Issue();
    TryDo("повторна видача вже виданого примірника",
        () => copy2.Issue());

    TryDo("повернення невиданого примірника",
        () => copy3.Return());

    Console.WriteLine();

    TryDo("порожній Id видачі",
        () => Loan.Open("", "C-001", "R-001", DateTime.Now));

    TryDo("порожній ReaderId",
        () => Loan.Open("L-010", "C-001", "  ", DateTime.Now));

    Loan loan2 = Loan.Open("L-002", "C-002", "R-002", new DateTime(2026, 10, 5));

    TryDo("дата повернення раніше дати видачі",
        () => loan2.Close(new DateTime(2026, 9, 1)));

    loan2.Close(new DateTime(2026, 10, 10));
    TryDo("повторне закриття вже закритої видачі",
        () => loan2.Close(new DateTime(2026, 10, 11)));

    TryDo("нотатка до закритої видачі",
        () => loan2.AddNote("Спроба додати нотатку", DateTime.Now));

    TryDo("порожній текст нотатки",
        () =>
        {
            Loan tempLoan = Loan.Open("L-099", "C-099", "R-099", DateTime.Now);
            tempLoan.AddNote("   ", DateTime.Now);
        });

    Console.WriteLine();
    Console.WriteLine($"  Стан copy2 після відмов: {copy2}");
    Console.WriteLine($"  Стан copy3 після відмов: {copy3}");
    Console.WriteLine($"  Стан loan2 після відмов: {loan2}");
    Console.WriteLine();

    Console.WriteLine("=== Додаткове 1: ImportResult → доменні сутності ===");
    Console.WriteLine();

    var importItems = new List<BookDto>
    {
        new("C-100", "978-0-00-000001-0", "Кобзар", 1840),
        new("C-101", "978-0-00-000002-7", "Тигролови", 1944),
        new("", "978-0-00-000003-4", "Без ідентифікатора", 2000),
        new("C-103", "", "Без ISBN", 2001),
        new("C-104", "978-0-00-000004-1", "Лісова пісня", 1911),
    };
    var importErrors = new List<string> { "рядок 6: рік '1xyz' не є цілим числом" };
    var importResult = new ImportResult<BookDto>(importItems, importErrors);

    var domainResult = DomainImporter.ImportBookCopies(importResult);

    Console.WriteLine($"  Успішно створено: {domainResult.Items.Count} примірників");
    foreach (var item in domainResult.Items)
        Console.WriteLine($"    {item}");

    Console.WriteLine($"  Помилки ({domainResult.Errors.Count}):");
    foreach (var error in domainResult.Errors)
        Console.WriteLine($"    ! {error}");
    Console.WriteLine();

    Console.WriteLine("=== Додаткове 2: міжсутнісний інваріант (≥5 відкритих видач) ===");
    Console.WriteLine();

    string readerId = "R-100";
    var openLoans = new List<Loan>();

    for (int i = 1; i <= 5; i++)
    {
        var copy = BookCopy.Create($"C-2{i:D2}", $"978-0-00-00010{i}-0");
        copy.Issue();

        var loan = Loan.Open($"L-2{i:D2}", copy.Id, readerId,
                             new DateTime(2026, 10, i));
        openLoans.Add(loan);
        Console.WriteLine($"  Видача {i}: {loan.Id} → {copy.Id}");
    }

    Console.WriteLine($"  Відкритих видач у читача {readerId}: {openLoans.Count}");

    TryDo("видача 6-го примірника читачу з 5 відкритими видачами",
        () =>
        {
            int activeLoans = openLoans.Count(l => l.Status == LoanStatus.Open);
            if (activeLoans >= 5)
                throw new DomainException(
                    $"Читач {readerId} має {activeLoans} відкритих видач, " +
                    $"максимально дозволено 5. Спочатку поверніть хоча б один примірник.");

            var extraCopy = BookCopy.Create("C-299", "978-0-00-001099-0");
            extraCopy.Issue();
            Loan.Open("L-299", extraCopy.Id, readerId, DateTime.Now);
        });

    Console.WriteLine();
    Console.WriteLine("  ℹ Цей інваріант охоплює ДВІ сутності (Loan + Reader).");
    Console.WriteLine("    Його виносять у сервіс (тиждень 5), бо сутність");
    Console.WriteLine("    не має доступу до колекції видач іншого агрегату.");
    Console.WriteLine();

    Console.WriteLine("=== Додаткове 3: enum LoanStatus + switch expression ===");
    Console.WriteLine();

    Loan loan3 = Loan.Open("L-300", "C-300", "R-300", new DateTime(2026, 10, 1));
    Console.WriteLine($"  Стан: {loan3.Status}");

    loan3.Close(new DateTime(2026, 10, 10));
    Console.WriteLine($"  Стан: {loan3.Status}");

    TryDo("перехід Closed → Closed (заборонено)",
        () => loan3.Close(new DateTime(2026, 10, 11)));

    Console.WriteLine();
    Console.WriteLine("  ℹ Перевірка допустимих переходів виконується в методі Loan.Close()");
    Console.WriteLine("    через switch expression: Open → Closed (дозволено),");
    Console.WriteLine("    Closed → Closed (DomainException, з ЛР8).");
}

static void PrintBooks(ImportResult<BookDto> result)
{
    Console.WriteLine($"Завантажено записів: {result.Items.Count}");
    foreach (BookDto b in result.Items.Take(5))
        Console.WriteLine($"  {b.Id,-6} {b.Isbn,-17} {b.Title,-30} {b.Year,4}  {b.Author ?? "—"}");

    PrintErrors(result.Errors);

    var stats = new ImportStats(result.Items.Count + result.Errors.Count, result.Items.Count, result.Errors.Count);
    Console.WriteLine($"Статистика: {stats}");
}

static void PrintLibrary(LibraryImportResult result)
{
    Console.WriteLine($"Книг: {result.Books.Count}");
    foreach (BookDto b in result.Books.Take(5))
        Console.WriteLine($"  {b.Id,-6} {b.Isbn,-17} {b.Title,-30} {b.Year,4}  {b.Author ?? "—"}");

    Console.WriteLine($"Читачів: {result.Readers.Count}");
    foreach (ReaderDto r in result.Readers.Take(5))
        Console.WriteLine($"  {r.Id,-6} {r.FullName,-30} {r.Email,-28} {r.Phone ?? "—"}");

    PrintErrors(result.Errors);
    Console.WriteLine($"Статистика: {result.Stats}");
}

static void PrintErrors(IReadOnlyList<string> errors)
{
    if (errors.Count == 0)
        return;

    Console.WriteLine($"Пропущено рядків: {errors.Count}");
    foreach (string e in errors)
        Console.WriteLine($"  ! {e}");
}

static void PrintEnvironment()
{
    EnvironmentReport report = EnvironmentInfo.Collect();

    Console.WriteLine("CrossApp - Environment Information");
    Console.WriteLine(new string('-', 52));
    Console.WriteLine($"OS             : {report.OsDescription}");
    Console.WriteLine($"Runtime        : {report.FrameworkDescription}");
    Console.WriteLine($"Architecture   : {report.ProcessArchitecture}");
    Console.WriteLine($"RID (detected) : {report.DetectedRid}");
    Console.WriteLine($"RID (from .NET): {report.ReportedRid}");
    Console.WriteLine($"Directory      : {report.BaseDirectory}");
    Console.WriteLine($"Build Note     : {EnvironmentInfo.GetBuildNote()}");
}

static async Task<int> RunImportAsync(string[] args, AppSettings settings)
{
    string[] positional = Array.FindAll(args, a => !a.StartsWith("--"));
    string dataPath = positional.Length > 1 ? StoreFactory.ResolveInput(positional[1]) : StoreFactory.Sample("editions.json");
    int? timeoutMs = IntOption(args, "--timeout");
    int delayMs = IntOption(args, "--delay") ?? 0;
    bool stream = args.Contains("--stream") || delayMs > 0;
    int? bigCount = args.Any(a => a == "--big" || a.StartsWith("--big=")) ? IntOption(args, "--big") ?? 300_000 : null;

    // великий файл завжди імпортуємо в пам'ять: FileBookStore перезаписує JSON після кожного Add
    IBookStore store = bigCount is null ? StoreFactory.Create(args, settings.DataFile) : new InMemoryBookStore(SampleData.BookCopies());
    var service = new LendingService(store);
    var importer = new JsonCatalogImporter();
    var progress = new ConsolePercentProgress();
    int before = store.List().Count;

    Console.WriteLine($"Сховище: {store.GetType().Name}, примірників до імпорту: {before}");
    Console.WriteLine($"Режим: {(stream ? "потоковий (IAsyncEnumerable)" : "списком (LoadAsync)")}" +
                      $"{(timeoutMs is { } t ? $", таймаут {t} мс" : "")}{(delayMs > 0 ? $", затримка {delayMs} мс/запис" : "")}");
    Console.WriteLine("Ctrl+C — скасувати імпорт.");

    using var cts = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

    string? tempFile = null;
    try
    {
        if (bigCount is { } count)
        {
            tempFile = await ImportDemo.WriteBigCatalogAsync(count, cts.Token);
            dataPath = tempFile;
            Console.WriteLine($"Згенеровано тимчасовий файл на {count:N0} записів: {tempFile}");
        }
        Console.WriteLine($"Файл: {dataPath}");
        Console.WriteLine();

        Func<CancellationToken, Task<int>> import = stream
            ? token => service.ImportStreamAsync(
                  ImportDemo.Throttle(importer.StreamAsync(dataPath, token), TimeSpan.FromMilliseconds(delayMs), token), token)
            : token => service.ImportAsync(importer, dataPath, progress, token);

        int added = timeoutMs is { } ms
            ? await TimeoutRunner.RunAsync(import, TimeSpan.FromMilliseconds(ms), cts.Token)   // зв'язані токени
            : await import(cts.Token);

        progress.Finish();
        Console.WriteLine($"Імпортовано записів: {added}");
        Console.WriteLine($"Примірників у сховищі: {store.List().Count}");
        return 0;
    }
    catch (OperationCanceledException ex)          // першим: скасування — не збій
    {
        progress.Finish();
        Console.WriteLine(ex.InnerException is TimeoutException timeout
            ? $"Імпорт скасовано: {timeout.Message}."
            : "Імпорт скасовано.");
        Console.WriteLine($"  Додано до скасування: {store.List().Count - before}");
        return 2;
    }
    catch (DomainException ex)
    {
        progress.Finish();
        Console.WriteLine($"Дані відхилено: {ex.Message}");
        Console.WriteLine($"  Додано до помилки: {store.List().Count - before}");
        return 3;
    }
    catch (FileNotFoundException)
    {
        Console.WriteLine($"Файл не знайдено: {Path.GetFullPath(dataPath)}");
        return 1;
    }
    catch (StorageException ex)
    {
        progress.Finish();
        Console.WriteLine($"Файл пошкоджено: {ex.Message}");
        Console.WriteLine($"  Причина ({ex.InnerException?.GetType().Name}): {ex.InnerException?.Message}");
        return 4;
    }
    catch (IOException ex)
    {
        Console.WriteLine($"Помилка вводу-виводу: {ex.Message}");
        return 5;
    }
    finally
    {
        if (tempFile is not null) File.Delete(tempFile);
    }
}

static int? IntOption(string[] args, string name)
{
    string? raw = args.FirstOrDefault(a => a.StartsWith(name + "=", StringComparison.Ordinal))?[(name.Length + 1)..];
    return int.TryParse(raw, out int value) && value >= 0 ? value : null;
}
