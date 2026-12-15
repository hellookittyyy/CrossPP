# CrossApp
Наскрізний проєкт з крос-платформного програмування.

**Предметна область:** Бібліотека. 
**Сутності:** Book, BookCopy, Reader, Loan.
**Призначення:** облік видач примірників книг читачам 

## Запуск
```bash
dotnet build
dotnet run --project src/Cli 
dotnet run --project src/Cli -- --json
dotnet run --project src/Cli -- --events          # лабораторна 6
dotnet run --project src/Cli -- report-all        # лабораторна 7 (усі звіти)
dotnet run --project src/Cli -- import-catalog    # лабораторна 8 (async-імпорт)
dotnet run --project src/Cli -- export            # лабораторна 9 (експорт колекції в JSON)
dotnet run --project src/Cli -- config            # лабораторна 9 (ефективна конфігурація)
dotnet run --project src/Api                      # лабораторна 10: HTTP API на http://localhost:5080 (Scalar: /scalar/v1)
dotnet test                                       # Core.Tests + Api.Tests
```
> З лабораторної 9 демо-файли лежать у `samples/` (копіюються в `bin/.../samples`), а `data/` створюється під час запуску і ігнорується git. Старі команди на кшталт `-- data/sample.csv` працюють і далі: якщо файлу немає відносно поточного каталогу, береться однойменний файл із `samples/`.
**Середовище:** .NET SDK 10.0, macOS
## Додаткове завдання
Розмір каталогу publish для osx-arm64: 65 MB (self-contained, net10.0)
Розмір каталогу publish для win-x64: 77 MB (self-contained, net10.0)

## Лабораторна 2 – Class Library, Publish

### Структура solution
```
CrossApp/
  CrossApp.slnx
  README.md
  .gitignore
  src/
    Core/
      Core.csproj             (multi-targeting: net8.0;net10.0)
      EnvironmentInfo.cs      (namespace Core)
    Cli/
      Cli.csproj              (ProjectReference → Core)
      Program.cs
```

### Команди
```bash
dotnet build
dotnet run --project src/Cli
dotnet publish src/Cli -c Release -r osx-arm64 --self-contained true -f net10.0
dotnet publish src/Cli -c Release -r osx-arm64 --self-contained false -f net10.0
```

### Self-contained vs Framework-dependent

**Self-contained** — включає .NET Runtime, працює без встановленого .NET, але великий розмір.
**Framework-dependent** — лише код застосунку, потрібен встановлений .NET Runtime.

| RID | Режим | Розмір publish | Потрібен runtime |
|-----|-------|---------------|------------------|
| osx-arm64 | self-contained | ~65 МБ | ні |
| osx-arm64 | framework-dependent | ~0.3 МБ | так (.NET 10) |
| win-x64 | self-contained | ~77 МБ | ні |
| win-x64 | framework-dependent | ~0.2 МБ | так (.NET 10) |

### Конвенції каталогів Core
- `Core/Dto/` — record-типи формату даних
- `Core/Domain/` — сутності з поведінкою та інваріантами
- `Core/Storage/` — реалізації сховищ

## Лабораторна 3 – Parsing, Pattern Matching

### Структура
- `Core/Dto/` — містить виключно типи даних (records): `BookDto.cs`, `ReaderDto.cs`, `ImportResult.cs`.
- `Core/Import/` — містить бізнес-логіку парсингу файлів: `BookCsvImporter.cs`, `BookJsonImporter.cs`, `LibraryCsvImporter.cs` тощо.
- `data/` — містить файли з даними (`sample.csv`, `sample.json`, `mixed.csv`) для тестування парсерів.

### Особливості реалізації
- Використано **C# Pattern Matching** (List patterns, Property patterns, Relational patterns) замість багаторазових `.Split()` та `if-else`.
- Числа обробляються з `CultureInfo.InvariantCulture`.
- Реалізовано збір помилок без переривання парсингу файлу.
- **Додаткові завдання:**
  1. Реалізовано JSON-імпортер через `System.Text.Json` із підтримкою збору помилок.
  2. Реалізовано читання змішаних файлів (книги та читачі в одному CSV) через один `switch` (`LibraryCsvImporter`).
  3. Виведено статистику парсингу (`ImportStats`).

### Команди для тестування
```bash
# Базове завдання (CSV)
dotnet run --project src/Cli -- data/sample.csv

# Додаткове завдання 1 (JSON)
dotnet run --project src/Cli -- data/sample.json

# Додаткове завдання 2 (Змішаний CSV)
dotnet run --project src/Cli -- --mixed data/mixed.csv
```

## Лабораторна 4 – Доменна модель: сутності, інваріанти, інкапсуляція

### Сутності

- **BookCopy** — примірник книги (`Id`, `Isbn`, `IsIssued`). Операції: `Issue()`, `Return()`.
- **Loan** — видача примірника читачу (`Id`, `CopyId`, `ReaderId`, `IssuedOn`, `ReturnedOn`, `Status`). Операції: `Open()`, `Close()`, `AddNote()`. Агрегат із колекцією `LoanNote`.
- **LoanNote** — нотатка до видачі (value object, незмінний після створення).
- **LoanStatus** — enum: `Open`, `Closed`.

### Зв'язок сутностей

`BookCopy` ← `Loan` (за `CopyId`). `Loan` містить колекцію `LoanNote` (агрегат).

### Інваріанти

| # | Правило | Тип винятку | Метод |
|---|---------|-------------|-------|
| 1 | Id примірника не може бути порожнім | `ArgumentException` | `BookCopy.Create` |
| 2 | ISBN не може бути порожнім | `ArgumentException` | `BookCopy.Create` |
| 3 | Не можна видати вже виданий примірник | `DomainException` (до ЛР8 — `InvalidOperationException`) | `BookCopy.Issue` |
| 4 | Не можна повернути невиданий примірник | `DomainException` (до ЛР8 — `InvalidOperationException`) | `BookCopy.Return` |
| 5 | Id видачі не може бути порожнім | `ArgumentException` | `Loan.Open` |
| 6 | CopyId не може бути порожнім | `ArgumentException` | `Loan.Open` |
| 7 | ReaderId не може бути порожнім | `ArgumentException` | `Loan.Open` |
| 8 | Дата повернення не може бути раніше дати видачі | `ArgumentOutOfRangeException` | `Loan.Close` |
| 9 | Не можна закрити вже закриту видачу | `DomainException` (до ЛР8 — `InvalidOperationException`) | `Loan.Close` |
| 10 | Текст нотатки не може бути порожнім | `ArgumentException` | `LoanNote.Create` |
| 11 | Не можна додати нотатку до закритої видачі | `DomainException` (до ЛР8 — `InvalidOperationException`) | `Loan.AddNote` |

### Додаткові завдання

1. **ImportResult → доменні сутності** (`DomainImporter.ImportBookCopies`): бере `ImportResult<BookDto>` і повертає `ImportResult<BookCopy>` із зібраними помилками інваріантів.
2. **Міжсутнісний інваріант**: не видати примірник читачу з ≥ 5 відкритих видач. Такі правила виносять у сервіс (тиждень 5), бо сутність не має доступу до колекції видач іншого агрегату.
3. **Enum LoanStatus** (`Open`, `Closed`) з перевіркою допустимих переходів через `switch expression` у `Loan.Close()`.

### Структура

```
src/Core/
  Dto/
    BookDto.cs              (record з тижня 3 — DTO книги)
    ReaderDto.cs            (record з тижня 3 — DTO читача)
    BookCopyDto.cs          (НОВЕ: DTO примірника)
    LoanDto.cs              (НОВЕ: DTO видачі)
    LoanNoteDto.cs          (НОВЕ: DTO нотатки)
    ImportResult.cs
  Domain/                   (НОВЕ: сутності з поведінкою)
    BookCopy.cs             (примірник книги)
    Loan.cs                 (видача — агрегат із нотатками)
    LoanNote.cs             (нотатка — value object)
    LoanStatus.cs           (enum стану видачі)
    DomainImporter.cs       (перетворення ImportResult → доменні сутності)
  Import/
    BookCsvImporter.cs
    BookJsonImporter.cs
    LibraryCsvImporter.cs
src/Cli/
  Program.cs                (сценарії «успіх» + «порушення інваріанту»)
```

### Команди

```bash
dotnet run --project src/Cli -- --domain
```

## Лабораторна 5 – Інверсія залежностей, сховище, сервіс, Composition Root

### Предметна область та компоненти
- **Домен:** Бібліотека
- **Головна сутність сховища:** `BookCopy` (примірник книги)
- **Інтерфейс сховища:** `Core.Abstractions.IBookStore`
- **Реалізації сховища:**
  1. `Core.Storage.InMemoryBookStore` — збереження в `Dictionary<string, BookCopy>` у пам'яті (засівання даними через `SampleData.BookCopies()`). Дані зникають після завершення роботи програми.
  2. `Core.Storage.FileBookStore` — кешування в пам'яті, ледаче завантаження (`EnsureLoaded`) та скидання змін на диск (`Flush`) у форматі JSON (`data/catalog.json`) через DTO (`BookCopyDto`). Кожен запис списку містить і дані примірника (`Id`, `Isbn`, `IsIssued`), і дані видання (`Title`, `Author`). Дані накопичуються між перезапусками.
  3. `Core.Storage.CachingBookStore` *(додаткове завдання 1)* — патерн **Декоратор**, що обгортає будь-який `IBookStore`, кешуючи запити `List()` та `GetById(id)` і скидаючи кеш під час мутацій (`Add`, `Update`, `Remove`).
- **Сервіс:** `Core.Services.LendingService` — містить бізнес-операції:
  - `AddBook(isbn, [title], [author], [id])` — створення примірника (з даними видання) з генерацією унікального ідентифікатора (`Guid.NewGuid().ToString("N")[..8]`) та збереження;
  - `IssueCopy(id)` — видача примірника читачу (перевірка стану та виклик `copy.Issue()`); у лабораторній 6 сигнатура стала `IssueCopy(id, readerId, dueDate)`, бо подія видачі несе читача і термін повернення;
  - `ReturnCopy(id)` — повернення примірника до бібліотеки (виклик `copy.Return()`);
  - `RemoveCopy(id)` — видалення примірника зі сховища;
  - `All()` — отримання повного списку примірників (`IReadOnlyList<BookCopy>`);
  - `Find(id)` — пошук примірника за ID (повертає `BookCopy?`);
  - `Search(predicate)` *(додаткове завдання 2)* — фільтрація з предикатом `Func<BookCopy, bool>` (підготовка до LINQ).
- `Search(predicate)` у лабораторній 6 перейменовано на `FindAll(predicate)` (за методичкою).
- **Фабрика сховищ:** `Cli.StoreFactory` *(додаткове завдання 3)* — інкапсулює логіку вибору реалізації та конфігурацію шляхів до файлу за аргументами CLI.

### Схема залежностей
```
Cli (Program.cs / StoreFactory)
  │
  ├──► LendingService (Core.Services)
  │      │
  │      └──► IBookStore (Core.Abstractions) ◄────┐ (реалізує)
  │                                               │
  │──► [instantiates] ───────────────┬────────────┴─────────────┐
                                     │                          │
                           InMemoryBookStore              FileBookStore
                         (Core.Storage, Dictionary)    (Core.Storage, JSON)
                                                                │
                                                                ▼
                                                        data/catalog.json
```
- Проєкт `Core` містить лише абстракцію `IBookStore`, доменну логіку та сервіс `LendingService`.
- `LendingService` приймає `IBookStore` у конструкторі (`Dependency Injection`) і не має залежностей від файлової системи чи конкретних класів сховищ (`Dependency Inversion`).
- `Program.cs` є єдиним місцем застосунку (**Composition Root**), де створюються конкретні екземпляри класів.

### Методи інтерфейсу IBookStore
| Метод | Сигнатура | Призначення |
|-------|-----------|-------------|
| `List` | `IReadOnlyList<BookCopy> List()` | Повертає список усіх примірників; повертає `IReadOnlyList`, щоб клієнтський код не міг мутувати колекцію в обхід методів сховища |
| `GetById` | `BookCopy? GetById(string id)` | Знаходить примірник за ID; тип результату `BookCopy?` (nullable), оскільки запис може бути відсутній |
| `Add` | `void Add(BookCopy item)` | Додає новий примірник; перевіряє унікальність ID у колекції (`ContainsKey`), викидаючи `DomainException` (до ЛР8 — `InvalidOperationException`) при колізії |
| `Update` | `void Update(BookCopy item)` | Оновлює стан наявного примірника у сховищі |
| `Remove` | `bool Remove(string id)` | Видаляє примірник за ID; повертає `true`, якщо запис знайдено і видалено |

### Фрагмент Composition Root (Program.cs)
```csharp
bool useFile = args.Contains("--file");
string dataPath = StoreFactory.DataPath();   // data/catalog.json

IBookStore store = useFile
    ? new FileBookStore(dataPath)
    : new InMemoryBookStore(SampleData.BookCopies());

var service = new LendingService(store);
```

### Структура проєкту після тижня 5
```
src/Core/
  Abstractions/
    IBookStore.cs              (НОВЕ: контракт сховища)
  Storage/
    InMemoryBookStore.cs       (НОВЕ: реалізація в пам'яті через Dictionary)
    FileBookStore.cs           (НОВЕ: реалізація у файлі data/catalog.json)
    CachingBookStore.cs        (НОВЕ: додаткове завдання 1 — патерн Декоратор)
  Services/
    LendingService.cs          (НОВЕ: бізнес-операції бібліотеки)
  SampleData.cs                (НОВЕ: 20 зразкових записів BookCopy)
  Domain/
    BookCopy.cs                (сутність примірника книги)
    Loan.cs                    (агрегат видачі)
    LoanNote.cs                (нотатка)
    LoanStatus.cs              (enum)
    DomainImporter.cs
  Dto/
    BookCopyDto.cs             (формат збереження)
    BookDto.cs
    LoanDto.cs
    LoanNoteDto.cs
    ReaderDto.cs
    ImportResult.cs
  Import/
    BookCsvImporter.cs
    BookJsonImporter.cs
    LibraryCsvImporter.cs
src/Cli/
  Program.cs                   (Composition Root + сценарії демонстрації та відмови)
  StoreFactory.cs              (НОВЕ: додаткове завдання 3 — фабрика сховищ)
data/
  catalog.json                 (створюється автоматично під час запуску з --file)
```

### Команди для тестування

```bash
# 1. Запуск у режимі пам'яті (InMemoryBookStore)
# Дані засіваються з SampleData (20 записів), після виходу зміни зникають:
dotnet run --project src/Cli

# 2. Запуск у файловому режимі (FileBookStore)
# Дані зберігаються у data/catalog.json та накопичуються між повторними запусками:
dotnet run --project src/Cli -- --file

# 3. Перегляд збереженого файлу даних:
cat data/catalog.json

# 4. Запуск доменної моделі (Лабораторна 4):
dotnet run --project src/Cli -- --domain

# 5. Запуск імпорту CSV / JSON (Лабораторна 3):
dotnet run --project src/Cli -- data/sample.csv
dotnet run --project src/Cli -- data/sample.json
dotnet run --project src/Cli -- --mixed data/mixed.csv
```

## Лабораторна 6 – Доменні події, делегати Action/Func, лямбди

### Мета
`LendingService` сповіщає зовнішній код про зміни стану через подію `Changed`, не знаючи, хто і як ці сповіщення обробляє. Консоль і файл `logs/app.log` — це обробники в `Cli`; у `Core` немає жодного `Console.WriteLine` і жодного запису журналу.

### Структура після тижня 6
```
src/Core/
  Events/
    LibraryChangeKind.cs          (НОВЕ: enum виду зміни)
    LibraryChangedEventArgs.cs    (НОВЕ: дані події, нащадок EventArgs)
  Abstractions/
    INotificationSink.cs          (НОВЕ: додаткове завдання 1)
  Services/
    LendingService.cs             (ЗМІНЕНО: event Changed + OnChanged + FindAll(Func))
  Import/
    BookCsvImporter.cs            (ЗМІНЕНО: Action<string>? onSkipped — додаткове завдання 2)
    BookJsonImporter.cs           (ЗМІНЕНО: те саме)
    LibraryCsvImporter.cs         (ЗМІНЕНО: те саме)
src/Cli/
  Program.cs                      (ЗМІНЕНО: сценарій --events — підписка, відписка, журнал)
  Notifications/
    ChangeFormatter.cs            (НОВЕ: один формат рядка події для обробника і приймачів)
    ConsoleSink.cs                (НОВЕ: INotificationSink → консоль)
    FileSink.cs                   (НОВЕ: INotificationSink → файл)
    CompositeSink.cs              (НОВЕ: кілька приймачів як один)
logs/app.log                      (створюється під час запуску в AppContext.BaseDirectory)
```

### Команди
```bash
dotnet run --project src/Cli -- --events           # сховище в пам'яті
dotnet run --project src/Cli -- --events --file    # FileBookStore (data/catalog.json)
cat src/Cli/bin/Debug/net10.0/logs/app.log          # журнал подій (повний шлях друкується на старті)
```

## Лабораторна 8 – async/await, скасування, доменні винятки, unit-тести Core

### Як запустити
```bash
dotnet test                                                   # 31 тест, усі зелені
dotnet test --collect:"XPlat Code Coverage"                   # покриття (додаткове завдання 4)

dotnet run --project src/Cli -- import-catalog                # data/editions.json → «Імпортовано записів: 17»
dotnet run --project src/Cli -- import-catalog --file         # імпорт у FileBookStore; повторний запуск → 0 (ідемпотентність)
dotnet run --project src/Cli -- import-catalog data/editions-broken.json      # «Дані відхилено: Запис 4 ...»
dotnet run --project src/Cli -- import-catalog data/editions-malformed.json   # StorageException із JsonException усередині
dotnet run --project src/Cli -- import-catalog data/nope.json                 # «Файл не знайдено: ...»
```

### Як перевірити скасування
```bash
# Ctrl+C: потоковий імпорт з затримкою 0,5 с між записами — натиснути Ctrl+C посеред виводу
dotnet run --project src/Cli -- import-catalog --delay=500

# Таймаут (зв'язані токени): 300 мс на запис, ліміт 2 с
dotnet run --project src/Cli -- import-catalog --stream --delay=300 --timeout=2000

# Великий файл: 400 000 записів генеруються у Path.GetTempPath() (видаляється у finally), ліміт 150 мс
dotnet run --project src/Cli -- import-catalog --big=400000 --timeout=150

# Той самий великий файл без ліміту — прогрес у відсотках (IProgress<int>)
dotnet run --project src/Cli -- import-catalog --big=200000
```
Параметри `import-catalog`: `[шлях]` (типово `data/editions.json`), `--file` (FileBookStore), `--stream` (IAsyncEnumerable), `--delay=мс` (імітація повільного джерела, вмикає `--stream`), `--timeout=мс`, `--big[=N]` (тимчасовий файл на N записів, завжди в пам'ять).

### Структура після тижня 8
```
src/Core/
  DomainException.cs                 (НОВЕ: порушення бізнес-правила)
  StorageException.cs                (НОВЕ: технічна помилка формату, InnerException = JsonException)
  Abstractions/ICatalogImporter.cs   (НОВЕ: ICatalogImporter.LoadAsync + ICatalogStreamImporter.StreamAsync)
  Storage/JsonCatalogImporter.cs     (НОВЕ: FileStream useAsync + DeserializeAsync / DeserializeAsyncEnumerable)
  Services/LendingService.cs         (ЗМІНЕНО: ImportAsync(importer, path, [progress], ct), ImportStreamAsync)
  Services/TimeoutRunner.cs          (НОВЕ: CreateLinkedTokenSource(user, timeout) — додаткове 2)
  Domain/BookCopy.cs, Domain/Loan.cs, Storage/*BookStore.cs   (ЗМІНЕНО: InvalidOperationException → DomainException)
src/Cli/
  Program.cs                         (ЗМІНЕНО: top-level await, Ctrl+C, окремі catch)
  Import/ConsolePercentProgress.cs   (НОВЕ: IProgress<int> малює відсотки — додаткове 3)
  Import/ImportDemo.cs               (НОВЕ: повільне джерело для демо Ctrl+C, генерація великого файлу)
tests/Core.Tests/                    (НОВЕ: xUnit, посилається лише на Core)
  LendingServiceTests.cs             (інваріанти й подія; у методичці — CatalogServiceTests.cs, у нас сервіс LendingService)
  ReportServiceTests.cs              (звіти тижня 7)
  ImportTests.cs                     (async-імпорт, скасування, таймаут, потоковий імпорт)
  TestData.cs, TestDoubles.cs        (фіксований набір із 7 примірників; фейкові імпортери, тимчасовий файл)
data/editions.json, editions-broken.json, editions-malformed.json   (НОВЕ: дані для демо в Cli, тести їх не читають)
```


## Лабораторна 9 – Шляхи, JSON, конфігурація, Secrets

### Що зроблено
| # | Завдання | Де |
|---|----------|----|
| 1 | Жодних літералів `C:\`, `/home/`, `"\\"` у `src`; шляхи лише через `Path.Combine` / `Path.GetFullPath` | `StorageOptions.ResolveFullPath`, `StoreFactory` |
| 2 | `appsettings.json` + `appsettings.Development.json` (детальніший лог) + `appsettings.Production.json` | `src/Cli/` |
| 3 | `AppOptions` у Core, біндинг `config.Get<AppOptions>()` | `src/Core/Configuration/AppOptions.cs`, `src/Cli/Configuration/AppConfig.cs` |
| 4 | Перевизначення змінними `CROSSAPP_*` і окремо проста `CROSSAPP_DATA_PATH` | `AppConfig.Load` |
| 5 | `FileBookStore`: шлях із конфігурації, camelCase JSON із `BookCopyDto` (id, isbn, isIssued, title, author, genre, year), запис `.tmp` + `File.Move` | `src/Core/Storage/FileBookStore.cs`, `CatalogJson.cs` |
| 6 | Secret читається як `config["Integration:ApiKey"]`, друкується лише «присутній, довжина N» | `AppSettings.ApiKeyStatus` |
| 7 | Запуск з кореня solution і з `src/Cli` дає той самий файл (`AppContext.BaseDirectory`) | `StoreFactory`, `AppConfig` |
| 8 | README: профілі, таблиця ключів, приклади для PowerShell і bash | цей розділ |

Додатково:
- **AddCommandLine** (опційний пакет): `--Storage:DataPath=tmp` — найвищий пріоритет, перекриває навіть `CROSSAPP_DATA_PATH`.
- **Ключ варіанта `Library:LoanDays`** — термін повернення в `issue` і в демо ЛР5/ЛР6 (`сьогодні + LoanDays`).
- **Експорт у форматі варіанта** (видання: isbn, title, author, year, copies): `export-editions`.
- **Імпорт усієї колекції** з перевіркою всіх записів до першої зміни сховища, ідемпотентний; `--replace` — замінити колекцію.
- **Валідація налаштувань** (`AppOptions.Validate`): порожній шлях, ім'я файлу з каталогами, `LoanDays` поза 1–365, невідомий рівень логу → «Помилка конфігурації: …» замість винятку.
- **Команда `config`** — таблиця ефективних значень і джерело кожного ключа (json / user-secrets / змінна / командний рядок).
- **Профіль Production** зберігає дані в `Environment.SpecialFolder.LocalApplicationData/CrossApp`; user-secrets підключаються лише в Development.
- **Зіпсований JSON** у сховищі чи імпорті → «Файл пошкоджено: … (рядок, позиція)», без stack trace; старі PascalCase-файли ЛР5 читаються (`PropertyNameCaseInsensitive`).
- **16 нових тестів** (`tests/Core.Tests/StorageConfigTests.cs`): шляхи, атомарний запис, кирилиця без `\uXXXX`, round-trip, зіпсований файл, дублікати id, групування видань, валідація.

### Порядок джерел конфігурації
```
appsettings.json
  → appsettings.{CROSSAPP_ENVIRONMENT}.json     (типово Development)
  → user-secrets                                (лише Development; secrets.json поза репозиторієм)
  → змінні середовища з префіксом CROSSAPP_
  → аргументи командного рядка --Ключ:Підключ=значення
  → CROSSAPP_DATA_PATH перекриває Storage:DataPath (якщо в командному рядку його не задано явно)
```
Файли конфігурації читаються з `AppContext.BaseDirectory` (вони копіюються у вихідний каталог через `CopyToOutputDirectory`), тому поточний каталог процесу ні на що не впливає.

### Профілі
| | Development (типовий) | Production |
|---|---|---|
| Як увімкнути | нічого не робити або `CROSSAPP_ENVIRONMENT=Development` | `CROSSAPP_ENVIRONMENT=Production` |
| `Logging:MinimumLevel` | `Debug` — друкує профіль, базовий каталог, шлях до файлу, атомарний запис | `Warning` — лише попередження й помилки |
| Розташування даних | `src/Cli/bin/Debug/net10.0/data/catalog.json` (`AppContext.BaseDirectory`) | `LocalApplicationData/CrossApp/data/catalog.json` (macOS: `~/Library/Application Support`, Linux: `~/.local/share`, Windows: `%LOCALAPPDATA%`) |
| `Library:LoanDays` | 14 | 21 |
| user-secrets | підключені | не підключені — секрет лише зі змінної середовища |

### Таблиця ключів
| Ключ | Типово | Змінна середовища | Опис |
|------|--------|-------------------|------|
| `EnvironmentName` | `Development` | `CROSSAPP_EnvironmentName` | назва профілю у файлі (сам профіль обирає `CROSSAPP_ENVIRONMENT`) |
| `Logging:MinimumLevel` | `Information` (Dev: `Debug`, Prod: `Warning`) | `CROSSAPP_Logging__MinimumLevel` | `Trace`, `Debug`, `Information`, `Warning`, `Error`, `None` |
| `Storage:DataPath` | `data` | `CROSSAPP_Storage__DataPath` або просто `CROSSAPP_DATA_PATH` | каталог даних; відносний — від базового каталогу, абсолютний — як є |
| `Storage:FileName` | `catalog.json` | `CROSSAPP_Storage__FileName` | лише ім'я файлу, без каталогів |
| `Storage:UseLocalAppData` | `false` (Prod: `true`) | `CROSSAPP_Storage__UseLocalAppData` | базовий каталог = `LocalApplicationData/CrossApp` замість каталогу застосунку |
| `Library:LoanDays` | `14` (Prod: `21`) | `CROSSAPP_Library__LoanDays` | термін видачі, 1–365 днів |
| `Integration:ApiKey` | — (**не в appsettings**) | `CROSSAPP_Integration__ApiKey` | секрет: user-secrets або змінна середовища |

### Команди
```bash
dotnet run --project src/Cli -- config                              # профіль, файл даних, ключі і їх джерела
dotnet run --project src/Cli -- export                              # уся колекція → файл даних (порожнє сховище засівається SampleData)
dotnet run --project src/Cli -- export backup.json                  # копія колекції в довільний файл
dotnet run --project src/Cli -- export-editions                     # видання: isbn, title, author, year, copies → data/editions-summary.json
dotnet run --project src/Cli -- import                              # samples/editions.json → сховище (повторно — 0, ідемпотентно)
dotnet run --project src/Cli -- import backup.json --replace        # замінити колекцію вмістом файлу
dotnet run --project src/Cli -- import samples/editions-broken.json      # «Дані відхилено: … запис 4 …», сховище не змінилось
dotnet run --project src/Cli -- import samples/editions-malformed.json   # «Файл пошкоджено: … (рядок 3, позиція 127)»
dotnet run --project src/Cli -- issue C-002 R-007                   # видача, термін = сьогодні + Library:LoanDays
dotnet run --project src/Cli -- return C-002
dotnet run --project src/Cli -- export --Storage:DataPath=tmp       # аргумент командного рядка
```

### Secret: Integration:ApiKey
```bash
dotnet user-secrets init --project src/Cli                          # один раз: <UserSecretsId> у Cli.csproj (комітиться)
dotnet user-secrets set "Integration:ApiKey" "<ваш-ключ>" --project src/Cli
dotnet user-secrets list --project src/Cli
```
Значення зберігається поза репозиторієм:
- macOS / Linux: `~/.microsoft/usersecrets/26a2fa21-f7d7-4285-9bb1-29bd8279d3c9/secrets.json`
- Windows: `%APPDATA%\Microsoft\UserSecrets\26a2fa21-f7d7-4285-9bb1-29bd8279d3c9\secrets.json`

У консоль виводиться лише `ApiKey: присутній, довжина N`. `git status` після `user-secrets set` — чистий, `git grep` за значенням ключа — порожньо.

### Перевизначення змінними середовища
**bash / zsh (Linux, macOS)** — змінна діє лише для однієї команди:
```bash
CROSSAPP_DATA_PATH=/tmp/data dotnet run --project src/Cli -- export
CROSSAPP_Storage__DataPath=data-alt CROSSAPP_Storage__FileName=items.json dotnet run --project src/Cli -- export
CROSSAPP_Integration__ApiKey=from-env dotnet run --project src/Cli -- config
CROSSAPP_ENVIRONMENT=Production dotnet run --project src/Cli -- config
CROSSAPP_Library__LoanDays=30 dotnet run --project src/Cli -- issue C-002 R-001
```
Для всієї сесії терміналу: `export CROSSAPP_DATA_PATH=/tmp/data`, скасувати: `unset CROSSAPP_DATA_PATH`.

**PowerShell (Windows)** — змінна діє до закриття вікна:
```powershell
$env:CROSSAPP_DATA_PATH = "C:\Users\st\data"
dotnet run --project src/Cli -- export
$env:CROSSAPP_Storage__DataPath = "data-alt"; $env:CROSSAPP_Storage__FileName = "items.json"
$env:CROSSAPP_Integration__ApiKey = "from-env"
$env:CROSSAPP_ENVIRONMENT = "Production"
Remove-Item Env:CROSSAPP_DATA_PATH          # скасувати
```

### Структура після тижня 9
```
samples/                              (ПЕРЕНЕСЕНО з data/: демо-вхідні файли ЛР3, ЛР8, у git)
src/Core/
  Configuration/AppOptions.cs         (НОВЕ: AppOptions, StorageOptions.ResolveFullPath, LoggingOptions, LibraryOptions, Validate)
  Dto/EditionDto.cs                   (НОВЕ: видання isbn, title, author, year, copies, available)
  Storage/CatalogJson.cs              (НОВЕ: спільні JsonSerializerOptions, WriteAtomic, Export, ExportEditions, Read)
  Storage/FileBookStore.cs            (ЗМІНЕНО: camelCase + кирилиця, .tmp + File.Move, StorageException на зіпсований файл)
  Services/LendingService.cs          (ЗМІНЕНО: ImportCollection — синхронно, той самий IBookStore)
src/Cli/
  appsettings.json                    (НОВЕ: у git, без secrets)
  appsettings.Development.json        (НОВЕ: MinimumLevel = Debug)
  appsettings.Production.json         (НОВЕ: Warning, LocalApplicationData, LoanDays = 21)
  Configuration/AppConfig.cs          (НОВЕ: ConfigurationBuilder, CROSSAPP_DATA_PATH, джерело ключа)
  Logging/ConsoleLog.cs               (НОВЕ: журнал у stderr з рівнем із конфігурації)
  Lab09.cs                            (НОВЕ: config, export, export-editions, import, issue, return)
  StoreFactory.cs                     (ЗМІНЕНО: шлях приходить ззовні; samples поруч зі збіркою)
  Cli.csproj                          (ЗМІНЕНО: пакети Microsoft.Extensions.Configuration.*, UserSecretsId, копіювання appsettings і samples)
tests/Core.Tests/StorageConfigTests.cs (НОВЕ: 16 тестів)
data/                                 (створюється у рантаймі, у .gitignore)
```


## Лабораторна 10 – Minimal API: CRUD над Core, валідація, OpenAPI (Scalar)

Варіант **«Бібліотека»**: ресурс `/api/books` (isbn, title, author, year, copies) + фільтр `GET /api/books?author=...`.
`src/Api` — друга точка входу поряд із `src/Cli`; обидві використовують той самий `Core`, а `Core` не посилається на ASP.NET Core
(`grep -rl AspNetCore src/Core --exclude-dir=obj --exclude-dir=bin` — порожньо).

### Запуск і порт
Порт **5080** зафіксовано у `src/Api/Properties/launchSettings.json` (профіль `http`, `ASPNETCORE_ENVIRONMENT=Development`).
```bash
dotnet run --project src/Api                                     # профіль http → http://localhost:5080, Development
dotnet run --project src/Api --urls http://localhost:5080        # те саме явно (команда з методички)
dotnet run --project src/Api --launch-profile production         # Production: /openapi і /scalar → 404
```
| Адреса | Що там |
|---|---|
| http://localhost:5080/scalar/v1 | Scalar UI (лише Development) |
| http://localhost:5080/openapi/v1.json | OpenAPI-документ (лише Development) |
| http://localhost:5080/health | `{"status":"ok"}` |
| `src/Api/Api.http` | усі запити: CRUD-цикл (id з POST підставляється автоматично) і всі випадки помилок |

> «Address already in use» — порт зайнятий попереднім запуском: `lsof -i :5080`, зупинити той процес.
> Каталог при старті засівається `SampleData.Books()` — 16 видань (20 примірників ЛР5, згрупованих за ISBN), id `b-001…b-016`; вимкнути: `--Catalog:SeedSampleData=false`.
> Сховище в пам'яті: після перезапуску Api каталог повертається до початкового стану.

### Приклади curl
```bash
# CREATE → 201 + Location
curl -i -X POST http://localhost:5080/api/books -H "Content-Type: application/json" \
  -d '{"isbn":"978-617-12-0001-5","title":"Intermezzo (нове видання)","author":"Михайло Коцюбинський","year":2021,"copies":3}'

# READ (id з відповіді POST)
curl -i http://localhost:5080/api/books/<id>

# UPDATE — повна заміна
curl -i -X PUT http://localhost:5080/api/books/<id> -H "Content-Type: application/json" \
  -d '{"isbn":"978-617-12-0001-5","title":"Intermezzo. Вибрані новели","author":"Михайло Коцюбинський","year":2022,"copies":5}'

# DELETE → 204, потім GET → 404
curl -i -X DELETE http://localhost:5080/api/books/<id>
curl -i http://localhost:5080/api/books/<id>

# список: фільтр за автором, пошук, пагінація (кирилицю в URL треба кодувати — -G --data-urlencode)
curl -s -G http://localhost:5080/api/books --data-urlencode "author=коцюбинський" -d page=1 -d pageSize=2
curl -s -G http://localhost:5080/api/books --data-urlencode "search=собор"

# помилки
curl -i -X POST http://localhost:5080/api/books -H "Content-Type: application/json" \
  -d '{"isbn":"","title":"X","author":"","year":3000,"copies":-1}'                       # 400, errors по полях
curl -i -X POST http://localhost:5080/api/books -H "Content-Type: application/json"         # порожнє тіло → 400
curl -i -X POST http://localhost:5080/api/books -H "Content-Type: application/json" \
  -d '{"isbn":"978-617-12-0002-2","title":"T","author":"A","year":"abc","copies":1}'        # "abc" → 400, не 500
curl -i -X POST http://localhost:5080/api/books -d '{"isbn":"1"}'                            # без Content-Type → 415
curl -i -X POST http://localhost:5080/api/books -H "Content-Type: application/json" \
  -d '{"isbn":"978-966-97166-0-2","title":"Кобзар","author":"Тарас Шевченко","year":1840,"copies":1}'  # ISBN зайнятий → 409
```
PowerShell: замість `\` у кінці рядка — `` ` ``, а тіло краще передавати через `Invoke-RestMethod -Method Post -ContentType 'application/json' -Body '{...}'`.

### Що зроблено
| # | Завдання | Де |
|---|----------|----|
| 1 | `src/Api` створено командами `dotnet new web …`, `dotnet sln add`, reference на Core, пакети `Microsoft.AspNetCore.OpenApi 10.*`, `Scalar.AspNetCore 2.*`; Cli не змінювався і працює | `src/Api/Api.csproj`, `CrossApp.slnx` |
| 2 | П'ять маршрутів `/api/books`: GET список, GET `/{id}`, POST, PUT `/{id}`, DELETE `/{id}` + `?author=` | `src/Api/Endpoints/BookEndpoints.cs` |
| 3 | Вихідний `BookDto`, вхідний `SaveBookRequest`; доменний `Book` у JSON не віддається (мапінг `ToDto()` в Api) | `src/Api/Contracts/` |
| 4 | Валідація: обов'язкові рядки, межі довжини (ISBN ≤ 20, назва ≤ 200, автор ≤ 100), формат ISBN (10/13 цифр), рік 1450–поточний, copies 0–10000 → 400 ValidationProblemDetails | `src/Api/Validation/SaveBookRequestValidator.cs` |
| 5 | OpenAPI (`/openapi/v1.json`) і Scalar (`/scalar/v1`) лише в Development | `Program.cs`, тест `Production_OpenApiAndScalar_AreNotExposed` |
| 6 | `ICatalogStore` зареєстрований у DI (Singleton) і приходить параметром делегата | `Program.cs`, `BookEndpoints.cs` |
| 7 | `AddProblemDetails` + `UseExceptionHandler` (+ `UseStatusCodePages`): жодного stack trace, типу винятку чи шляху з диска | `src/Api/ErrorHandling/ExceptionHandlers.cs` |
| 8 | Порт 5080 у `launchSettings.json` і в README з curl | цей розділ |
| 9 | `Api.http` заповнено; цикл create-read-update-delete проходить, після DELETE GET → 404 | `src/Api/Api.http`, `tests/Api.Tests` |

### Звіт: додаткові завдання
Виконано всі 4 пункти з розділу «Додаткове завдання (опційно)».

| # | Завдання | Як зроблено | Перевірка |
|---|----------|-------------|-----------|
| 1 | Пагінація `GET /api/books?page=1&pageSize=20&search=...` → `{ items, total }` | `CatalogService.SearchAsync` у Core: фільтр `author`, пошук у назві / авторі / ISBN без урахування регістру, стабільне сортування (назва, потім id), `total` рахується після фільтра. Відповідь `PagedResponse<BookDto>` = `{ items, total, page, pageSize }`. `page < 1`, `pageSize ∉ 1..100` або `page=abc` → 400 | `?page=2&pageSize=5` → 5 книг, `total: 16`; `search=собор` → 1 книга; `page=0&pageSize=500` → 400 з `errors.page` і `errors.pageSize` |
| 2 | Валідація на FluentValidation через `AddEndpointFilter` | `SaveBookRequestValidator : AbstractValidator<SaveBookRequest>` (межі з констант `Book`, одна помилка на поле) + узагальнений `ValidationFilter<T> : IEndpointFilter` на POST і PUT. З помилками обробник маршруту не викликається | POST `{"isbn":"","title":"X","author":"","year":3000,"copies":-1}` → 400, `errors`: Isbn, Author, Year, Copies |
| 3 | `DomainException` → 409 окремим обробником винятків | Сховище кидає `DomainException`, якщо ISBN уже зайнятий (POST або PUT). `DomainExceptionHandler : IExceptionHandler` — другий у ланцюжку BadRequest → Domain → Unhandled — віддає 409 ProblemDetails з текстом доменного винятку. У маршрутах немає `try/catch` | POST з ISBN «Кобзаря» → 409, `detail`: «Книга з ISBN 978-966-97166-0-2 уже є в каталозі (id=b-001).» |
| 4 | Інтеграційний тест на `WebApplicationFactory` (`tests/Api.Tests`) | `ApiFactory : WebApplicationFactory<Program>` (`public partial class Program;` у `Program.cs`), тест `Post_Returns201_AndGetByLocationReturns200`: POST → 201, GET за `Location` → 200 з тим самим DTO. Разом 32 тести: CRUD, 400, 415, 404, 409, пагінація, OpenAPI/Scalar, 500 без деталей | `dotnet test` → Api.Tests 32/32, Core.Tests 70/70 |

Понад завдання:
- Помилки зв'язування (`"year":"abc"`, обірваний JSON, порожнє тіло, масив замість об'єкта, `page=abc`) завжди дають 400 ProblemDetails з нашим текстом і JSON-шляхом поля (`$.year`), однаково в Development і Production (`RouteHandlerOptions.ThrowOnBadRequest = true` + `BadRequestExceptionHandler`).
- Кожна відповідь-помилка має `instance` (метод + шлях) і `traceId`, за яким деталі шукають у журналі сервера.
- Кирилиця, апостроф і тире у відповідях не екрануються (`'` → `'`), як і у файлах ЛР9.
- `.WithOpenApi()` не використано (у .NET 10 застарілий, ASPDEPR002) — описи query-параметрів додає `AddOpenApiOperationTransformer`.
- Сховище потокобезпечне: тест 200 паралельних POST з одним ISBN — рівно один успішний.
- 23 нові unit-тести Core (`tests/Core.Tests/CatalogTests.cs`): інваріанти `Book`, сховище (CRUD, дублікати, конкурентність, скасування), `CatalogService` (фільтр, пошук, сторінки).

### Структура після тижня 10
```
src/Core/
  Domain/Book.cs                      (НОВЕ: видання isbn, title, author, year, copies; get-only, фабрика Create з інваріантами)
  Abstractions/ICatalogStore.cs       (НОВЕ: async-контракт з CancellationToken — під EF Core на тижні 11)
  Storage/InMemoryCatalogStore.cs     (НОВЕ: потокобезпечне сховище під lock, унікальний ISBN)
  Services/CatalogService.cs          (НОВЕ: фільтр за автором, пошук, пагінація → PagedResult<Book>)
  SampleData.cs                       (ЗМІНЕНО: Books() — 16 видань з примірників SampleData)
src/Api/
  Program.cs                          (Composition Root: OpenAPI, ProblemDetails, обробники винятків, DI, Scalar)
  Contracts/BookDto.cs                (BookDto, PagedResponse<T>, HealthResponse, мапінг ToDto)
  Contracts/SaveBookRequest.cs        (вхідний DTO для POST і PUT)
  Endpoints/BookEndpoints.cs          (п'ять маршрутів /api/books, TypedResults + Results<...>)
  Validation/SaveBookRequestValidator.cs, ValidationFilter.cs   (FluentValidation + IEndpointFilter)
  ErrorHandling/ExceptionHandlers.cs  (400 / 409 / 500 через IExceptionHandler)
  Properties/launchSettings.json      (порт 5080, профілі http і production)
  appsettings.json, appsettings.Development.json, Api.http
src/Cli/                              (без змін, працює)
tests/Core.Tests/CatalogTests.cs      (НОВЕ: 23 тести)
tests/Api.Tests/                      (НОВЕ: WebApplicationFactory, 32 тести)
```
