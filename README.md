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
```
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
| 3 | Не можна видати вже виданий примірник | `InvalidOperationException` | `BookCopy.Issue` |
| 4 | Не можна повернути невиданий примірник | `InvalidOperationException` | `BookCopy.Return` |
| 5 | Id видачі не може бути порожнім | `ArgumentException` | `Loan.Open` |
| 6 | CopyId не може бути порожнім | `ArgumentException` | `Loan.Open` |
| 7 | ReaderId не може бути порожнім | `ArgumentException` | `Loan.Open` |
| 8 | Дата повернення не може бути раніше дати видачі | `ArgumentOutOfRangeException` | `Loan.Close` |
| 9 | Не можна закрити вже закриту видачу | `InvalidOperationException` | `Loan.Close` |
| 10 | Текст нотатки не може бути порожнім | `ArgumentException` | `LoanNote.Create` |
| 11 | Не можна додати нотатку до закритої видачі | `InvalidOperationException` | `Loan.AddNote` |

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
| `Add` | `void Add(BookCopy item)` | Додає новий примірник; перевіряє унікальність ID у колекції (`ContainsKey`), викидаючи `InvalidOperationException` при колізії |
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

### Самоперевірка перед здачею
- [x] Пошук у `src/Core` за `FileBookStore`: лише у файлі самої реалізації (`src/Core/Storage/FileBookStore.cs`), у сервісі — відсутній.
- [x] Пошук за `Console.` у `src/Core`: 0 збігів (Core не виконує ввід/вивід у консоль).
- [x] Повторні запуски з `--file` дають накопичення даних у `data/catalog.json`.
- [x] Якщо прибрати або закоментувати `FileBookStore`, `LendingService` все одно успішно компілюється.
- [x] Тип параметра конструктора `LendingService` — інтерфейс `IBookStore`, а не клас.
- [x] Жодного використання `Microsoft.Extensions.DependencyInjection` (ручне впровадження залежностей).

### Відповіді на запитання до захисту
1. **Що таке Composition Root і де він у проєкті?**  
   Composition Root — це єдина точка входу в застосунок, де створюються всі конкретні екземпляри класів і конфігуруються зв'язки між ними. У нашому проєкті це файл `src/Cli/Program.cs` (або допоміжна фабрика `StoreFactory.cs` у Cli).
2. **Чому сервіс не створює сховище сам? Наведіть два наслідки.**  
   Якщо сервіс сам викликає `new FileBookStore(...)`:
   - *Неможливість модульного тестування:* тест не зможе підставити швидке in-memory сховище або mock без доступу до реального диска.
   - *Жорстке зв'язування (tight coupling):* для зміни формату сховища (наприклад, перехід на базу даних або хмару) доведеться переписувати доменний сервіс.
3. **Різниця між Dependency Inversion і Dependency Injection:**  
   - *Dependency Inversion Principle (DIP)* — архітектурний принцип: високорівневі модулі (`LendingService`) не повинні залежати від низькорівневих (`FileBookStore`); обидва повинні залежати від абстракцій (`IBookStore`).
   - *Dependency Injection (DI)* — патерн реалізації, спосіб передачі залежності (об'єкта `IBookStore`) ззовні через конструктор, метод або властивість.
4. **Чому `List()` повертає `IReadOnlyList<BookCopy>`, а не `List<BookCopy>`?**  
   Щоб запобігти мутації внутрішньої колекції сховища ззовні (наприклад, через виклик `.Add()` чи `.Clear()` безпосередньо над повернутим списком), минаючи методи валідації сховища та збереження на диск.
5. **Що зміниться в LendingService, коли сховищем стане база даних?**  
   У `LendingService` не зміниться **жодного рядка коду**. Буде створено нову реалізацію `EfBookStore : IBookStore`, а в `Program.cs` (або `StoreFactory`) буде змінено один рядок створення об'єкта.
6. **Навіщо DTO між файлом і сутністю, якщо можна серіалізувати сутність?**  
   Доменна сутність має інкапсульований стан, приватні сетери, конструктори з валідацією та поведінкові методи. Серіалізатор вимагає або відкритих сетерів, або конструкторів без логіки. DTO відокремлює формат зовнішнього зберігання від моделі предметної області, дозволяючи змінювати схему JSON без ламання бізнес-правил сутності.
7. **Скільки методів має бути в інтерфейсі і чому не «більше про запас»?**  
   Лише ті методи, які безпосередньо потрібні клієнтам (принцип Interface Segregation Principle). Метод «про запас» змушує кожну реалізацію (пам'ять, файл, база даних, mock) писати й підтримувати зайвий код або викидати `NotImplementedException`.
8. **Як перевірити сервіс тестом, не торкаючись диска?**  
   Створити екземпляр `InMemoryBookStore`, передати його в конструктор `LendingService(store)` і протестувати бізнес-методи сервісу без жодних операцій введення/виведення з файловою системою.
9. **Чому FileBookStore кешує дані, а не читає файл на кожен виклик?**  
   Операції з диском (читання, парсинг JSON) повільні на кілька порядків порівняно з операціями в RAM. Кеш у `Dictionary` забезпечує миттєвий пошук за ID $O(1)$ та доступ до списку.
10. **Чи потрібен контейнер DI у консольному застосунку?**  
    Ні. Для консольного застосунку з невеликою кількістю сервісів ручне впровадження (Pure DI) через конструктор у `Program.cs` є простішим, наочнішим, не вимагає додаткових бібліотек і забезпечує сувору перевірку типів під час компіляції.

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

### Звіт

#### 1. Які зміни стану вважаються подіями і чому
Варіант «Бібліотека». Подія — це кожна **успішна** операція, що змінює фонд або доступність примірника:

| `LibraryChangeKind` | Операція сервісу | `Delta` (доступних примірників ISBN) | Чому це подія |
|---|---|---|---|
| `BookAdded` | `AddBook` | +1 | у фонді з'явився новий примірник |
| `CopyIssued` | `IssueCopy(id, readerId, dueDate)` | −1 | примірник видано читачу до певної дати — головна подія бібліотеки |
| `CopyReturned` | `ReturnCopy` | +1 | примірник знову доступний |
| `CopyRemoved` | `RemoveCopy` | −1 (0, якщо був виданий) | примірник списано з фонду |

Читання (`All`, `Find`, `FindAll`) стан не змінює, тому подій не дає. `LibraryChangedEventArgs` містить `CopyId`, `Isbn`, `Kind`, `Delta`, `AvailableAfter` (скільки примірників цього ISBN доступно після зміни), `ReaderId` і `DueDate` (для видачі) та `At`. Для `CopyIssued` підписник друкує «видано читачу X до дати Y».

#### 2. Оголошення події та OnChanged
```csharp
public event EventHandler<LibraryChangedEventArgs>? Changed;

private void OnChanged(BookCopy copy, LibraryChangeKind kind, int delta,
                       string? readerId = null, DateOnly? dueDate = null)
{
    var args = new LibraryChangedEventArgs(copy.Id, copy.Isbn, kind, delta,
                                           AvailableCount(copy.Isbn), readerId, dueDate);
    Changed?.Invoke(this, args);
    _sink?.Notify(args);
}
```
`OnChanged` викликається останнім рядком кожної змінюючої операції — після `copy.Issue()`/`copy.Return()` і `_store.Update(copy)`. Якщо інваріант кинув виняток, до `OnChanged` виконання не доходить.

#### 3. Підписники зараз і надалі
- **Зараз (тиждень 6):** локальна функція `OnCatalogChanged` у `Cli` — консоль + `logs/app.log`; лямбда-лічильник `countChange` із замиканням над `changes`.
- **Тиждень 8:** тест підписується на `Changed` і перевіряє, що операція сформувала саме одне сповіщення потрібного виду.
- **Тиждень 10:** логер (`ILogger`) проєкту **Api**.
- **Тиждень 12:** компонент **Blazor**, що перемальовує таблицю примірників (`AvailableAfter` якраз для неї).

У всіх випадках `Core` не змінюється — додається лише новий `+=`.

#### 4. Вивід консолі та `logs/app.log`
```
=== Крок 5: операції з активною підпискою (2 підписники) ===

  14:05:44 BookAdded    bc3cf673  +1 додано до фонду → доступно 2 (ISBN 978-966-97166-0-2)
  14:05:44 CopyIssued   bc3cf673  -1 видано читачу R-001 до 2026-11-09 → доступно 1 (ISBN 978-966-97166-0-2)
  14:05:44 CopyReturned bc3cf673  +1 повернено до бібліотеки → доступно 2 (ISBN 978-966-97166-0-2)
  Подій отримано: 3

=== Крок 6: сценарій відмови (підписка ще активна) ===

  [✓] видача неіснуючого примірника: перехоплено InvalidOperationException — Немає запису з id=NONEXISTENT-999.
  [✓] повернення невиданого примірника (інваріант BookCopy): перехоплено InvalidOperationException — Примірник bc3cf673 не виданий, повернення неможливе
  [✓] видача без ідентифікатора читача: перехоплено ArgumentException — Ідентифікатор читача обов'язковий (Parameter 'readerId')
  [✓] термін повернення в минулому: перехоплено ArgumentOutOfRangeException — Термін повернення 2026-10-25 має бути пізніше сьогоднішньої дати (Parameter 'dueDate')
  [✓] додавання примірника з порожнім ISBN: перехоплено ArgumentException — ISBN не може бути порожнім (Parameter 'isbn')
  [✓] додавання дубліката id: перехоплено InvalidOperationException — Запис з id=bc3cf673 уже існує.
  Подій отримано: 3 (до відмов було 3 — жодного рядка події)

=== Крок 5 (продовження): відписка через -= ===

  Подій отримано: 4
  Дані змінились: bc3cf673 [978-966-97166-0-2] «Кобзар», Тарас Шевченко — видано

  Після «-= (_, _) => changes++»: 5 — лічильник досі підписаний
  Після «-= countChange»:         5 — підписників не лишилось
```
`logs/app.log` (лише три операції, виконані до `-= OnCatalogChanged`):
```
14:05:44 BookAdded    bc3cf673  +1 додано до фонду → доступно 2 (ISBN 978-966-97166-0-2)
14:05:44 CopyIssued   bc3cf673  -1 видано читачу R-001 до 2026-11-09 → доступно 1 (ISBN 978-966-97166-0-2)
14:05:44 CopyReturned bc3cf673  +1 повернено до бібліотеки → доступно 2 (ISBN 978-966-97166-0-2)
```

#### 5. Подія проти прямого виклику логера
Якби `LendingService` сам викликав `Console.WriteLine` або `File.AppendAllText`, сервіс знав би, **куди** і **в якому форматі** йде сповіщення. Подія передає лише факт «що сталося», а реакцію визначає підписник. Два конкретні наслідки: **(1)** новий споживач (логер Api на тижні 10, Blazor на тижні 12) підключається одним `+=` у своєму проєкті — `Core` не перекомпільовується і не отримує залежності від консолі, файлової системи чи ASP.NET; **(2)** тест на тижні 8 підписується на `Changed` і перевіряє `Kind`/`Delta` у пам'яті — без перехоплення stdout і без читання файлу, а запуск тестів не засмічує диск журналами.

### Самоперевірка
- [x] `grep -rn --include='*.cs' -e Console -e logs src/Core` — нічого.
- [x] Кожна успішна операція дає рівно одне повідомлення (3 операції → 3 рядки, `changes = 3`).
- [x] Операція, що впала на інваріанті чи перевірці аргументів, не дала повідомлення (`changes` до і після відмов однаковий).
- [x] Після `-= OnCatalogChanged` обробник мовчить, дані при цьому змінюються; у `app.log` операції після відписки немає.
- [x] Подія оголошена як `event EventHandler<LibraryChangedEventArgs>?`, а не як public-поле делегата.

### Definition of Done
1. Тип даних події — `Core/Events/LibraryChangedEventArgs.cs` (+ `LibraryChangeKind`).
2. `event EventHandler<LibraryChangedEventArgs>? Changed` у `LendingService`, піднімається лише після успішної зміни.
3. `Core` не пише в консоль і в журнал.
4. `Cli` підписаний локальним методом `OnCatalogChanged`; другий підписник — лямбда `countChange`.
5. `-=` показано разом зі спостережуваним ефектом (немає рядка в консолі/журналі, лічильник +1, стан змінено), а також хибна відписка новою лямбдою.
6. `Func<BookCopy, bool>` у `FindAll`, `Action<string>?` у методах імпорту.
7. `logs/app.log` формується через `Path.Combine(AppContext.BaseDirectory, "logs", "app.log")`, каталог створює `Directory.CreateDirectory`.
8. README оновлено, коміт `lab06`.

### Додаткові завдання

#### 1. INotificationSink з ConsoleSink і FileSink (ручний DI)
`INotificationSink` оголошено в `Core/Abstractions`, реалізації — у `Cli/Notifications` (Core так і не знає про консоль і файли). Сервіс приймає приймач необов'язковим параметром конструктора поруч з `IBookStore`:
```csharp
var sinkService = new LendingService(
    new InMemoryBookStore(SampleData.BookCopies()),
    new CompositeSink(new ConsoleSink("  [sink] "), new FileSink(sinkLog)));
```
Порівняння з подією:

| | Подія `Changed` | `INotificationSink` у конструкторі |
|---|---|---|
| Хто визначає отримувачів | будь-хто з доступом до сервісу, у будь-який момент (`+=`/`-=`) | лише Composition Root, один раз під час створення |
| Кількість отримувачів | довільна, вбудований multicast | одна залежність; для кількох потрібен `CompositeSink` |
| Відписка | `-=` (потрібен той самий делегат) | неможлива без створення нового сервісу |
| Явність залежності | не видно з конструктора | видно з сигнатури конструктора, як `IBookStore` |
| Ризик витоку пам'яті | видавець тримає посилання на підписників, доки не `-=` | немає: сервіс і приймач живуть разом |
| Тестування | підписати лямбду, що збирає аргументи | передати фейковий `INotificationSink` |

Висновок: подія зручніша, коли споживачі з'являються й зникають динамічно (компонент Blazor), а приймач у конструкторі — коли сповіщення є обов'язковою, наперед відомою залежністю сервісу (аудит, журнал Api через DI-контейнер).

#### 2. Action<string> як параметр методу імпорту
`BookCsvImporter.Load(path, Action<string>? onSkipped = null)` (так само `BookJsonImporter` і `LibraryCsvImporter`) викликає `onSkipped` у момент пропуску рядка, а не лише повертає список помилок у кінці. Тут `Action`, бо імпортеру не потрібна відповідь від викликача, а `Func` знадобився б, якби викликач мав вирішувати, наприклад, «продовжувати чи зупинити імпорт». У `--events`:
```
  ⚠ пропущено рядок 11: id, ISBN або назва порожні
  ⚠ пропущено рядок 12: рік 2200 поза межами 1450–2026
  Прийнято: 8, пропущено (звіт через Action<string>): 2
```

#### 3. Чому async-обробник події — це async void і чим це небезпечно
Делегат `EventHandler<T>` має тип результату `void`, тому лямбда `async (s, e) => await ...` або метод `async void OnChanged(...)` компілюється як **async void**: повернути `Task` неможливо, бо сигнатуру задає подія. Наслідки:
1. **Видавець не чекає завершення.** `Changed?.Invoke(...)` повертає керування на першому `await` обробника; `LendingService` продовжує роботу, а запис у журнал чи БД ще не завершено. Порядок обробників «по черзі» зберігається лише до першого `await`, далі вони виконуються конкурентно.
2. **Винятки не перехоплюються викликачем.** Виняток з async void-методу не потрапляє в `try/catch` навколо `service.IssueCopy(...)`: він піднімається в `SynchronizationContext` (або в пул потоків, якщо контексту немає, як у консолі) і зазвичай **аварійно завершує процес**.
3. **Неможливо дочекатися в тесті.** Тест не має `Task`, на який можна зробити `await`, тому перевіряє стан до того, як обробник завершився — нестабільні («flaky») тести.
4. **Немає зворотного тиску й скасування** — немає `CancellationToken`, немає способу дізнатися, що всі обробники завершились перед виходом з програми (частину записів може бути втрачено).

Як пом'якшують: усередині async void-обробника обгортати все в `try/catch`; або замість події використовувати `Func<LibraryChangedEventArgs, Task>`/інтерфейс з методом `Task NotifyAsync(...)` і викликати `await Task.WhenAll(...)`. Детально — на тижні 8.

### Відповіді на запитання до захисту
1. **Чим `event` відрізняється від поля-делегата?** Ззовні події доступні лише `+=` і `-=`. З публічним полем будь-хто міг би викликати `service.Changed(...)` від імені сервісу (підробити сповіщення) або присвоїти `service.Changed = null` / `= handler` і стерти чужі підписки. `event` гарантує, що сповіщення піднімає лише `LendingService`, а підписники не заважають одне одному.
2. **Коли Action, коли Func, коли подія?** `Action` — передати дію, результат якої не потрібен (`onSkipped` в імпорті). `Func` — передати обчислення, від якого потрібна відповідь (`FindAll(Func<BookCopy,bool>)`). Подія — сповістити невідому заздалегідь кількість слухачів, що «щось сталося», нічого від них не очікуючи.
3. **Навіщо `?.Invoke`?** Без підписників поле події дорівнює `null`, і прямий виклик `Changed(this, args)` кинув би `NullReferenceException`. `?.` читає делегат один раз (потокобезпечно щодо відписки між перевіркою і викликом) і пропускає виклик, якщо підписників немає.
4. **Що, якщо один з підписників кине виняток?** Обробники викликаються синхронно по черзі; виняток перериває список — наступні підписники подію не отримають, а виняток вилетить із `IssueCopy`/`AddBook` до викликача, хоча стан уже змінено. Це показано в блоці «Порядок підписників і виняток у підписнику». Тому `OnCatalogChanged` обгортає запис у файл у `try/catch`.
5. **Чому подію піднімають після зміни стану?** Подія повідомляє про факт. Якщо підняти її до `copy.Issue()`, а інваріант кине виняток, підписники записали б у журнал видачу, якої не було. Крім того, підписник може читати стан сервісу (`AvailableAfter`), і він має бачити вже оновлені дані.
6. **Що таке замикання? Що захоплює лямбда-лічильник?** Замикання — лямбда разом із посиланням на змінні зовнішньої області. `countChange = (_, _) => changes++` захоплює локальну змінну `changes` (компілятор переносить її в прихований клас), тому інкремент у лямбді змінює саме ту змінну, яку потім друкує `Program`. `OnCatalogChanged` так само захоплює `logPath` і `logged`.
7. **Чому `-=` не працює з лямбдою «в один рядок»?** Кожен лямбда-вираз створює новий екземпляр делегата. `-= (_, _) => changes++` шукає в списку інший об'єкт, не знаходить і мовчки нічого не робить — у демо після цього лічильник далі зростає. Працює `-= countChange` (збережена змінна) або `-= OnCatalogChanged` (метод).
8. **Навіщо `sender` і чи використовується він?** `sender` — об'єкт, що підняв подію; дозволяє одному обробнику обслуговувати кілька видавців (наприклад, кілька `LendingService` для різних філій). У нашому `OnCatalogChanged` він не потрібен, а лямбда відкидає його через `_`.
9. **Де може виникнути витік пам'яті?** Видавець зберігає в списку делегатів посилання на підписника (і на все, що той захопив у замиканні). Якщо довгоживучий сервіс (singleton в Api, тиждень 10) отримав `+=` від короткоживучого об'єкта (компонент Blazor, тиждень 12) і той не зробив `-=` у `Dispose`, збирач сміття ніколи не звільнить компонент. У консолі сервіс і підписники живуть стільки ж, скільки процес, і вся пам'ять звільняється на виході, тому це не критично.
10. **Чому логування не можна викликати з Core?** (1) Core отримав би залежність від консолі/файлової системи/конкретного логера: Api і Blazor не мають консолі, а файлового журналу в браузері немає взагалі — довелося б міняти Core під кожного клієнта. (2) Тести сервісу писали б на диск і засмічували вивід, а перевірити «сповіщення сформовано» можна було б лише розбором тексту консолі чи файлу.
