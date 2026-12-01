using Core.Domain;
using Core.Events;
using Core.Services;
using Core.Storage;

namespace Core.Tests;

/// <summary>Асинхронний імпорт, скасування, доменні та технічні помилки (тиждень 8).</summary>
public class ImportTests
{
    private const string ValidJson = """
        [
          {"id": "E-1", "isbn": "978-617-679-195-8", "title": "Інтернат", "genre": "Роман", "year": 2017},
          {"id": "E-2", "isbn": "978-966-14-8350-6", "title": "Ворошиловград", "isIssued": true},
          {"id": "E-3", "isbn": "978-617-679-512-3", "title": "Солодка Даруся"}
        ]
        """;

    [Fact]   // 7) скасування: заздалегідь скасований токен
    public async Task ImportAsync_WhenAlreadyCancelled_Throws()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var service = new LendingService(new InMemoryBookStore());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.ImportAsync(new JsonCatalogImporter(), "any.json", cts.Token));
    }

    [Fact]   // 8) тимчасовий файл із некоректним записом → DomainException з номером запису
    public async Task LoadAsync_WithInvalidRecord_ThrowsDomainException_WithRecordNumber()
    {
        using var file = await TempFile.WriteAsync("""
            [
              {"id": "E-1", "isbn": "978-617-679-195-8", "title": "Інтернат"},
              {"id": "E-2", "isbn": "   ", "title": "Без ISBN"}
            ]
            """);
        try
        {
            var ex = await Assert.ThrowsAsync<DomainException>(
                () => new JsonCatalogImporter().LoadAsync(file.Path));

            Assert.StartsWith("Запис 2 (id E-2): ISBN не може бути порожнім", ex.Message);
            Assert.IsType<ArgumentException>(ex.InnerException);
        }
        finally
        {
            file.Dispose();   // явне видалення у finally (using теж видалить — повторно безпечно)
        }

        Assert.False(File.Exists(file.Path));
    }

    [Fact]
    public async Task LoadAsync_ReadsAllRecords_FromTempFile()
    {
        using var file = await TempFile.WriteAsync(ValidJson);

        var items = await new JsonCatalogImporter().LoadAsync(file.Path);

        Assert.Equal(["E-1", "E-2", "E-3"], items.Select(c => c.Id));
        Assert.True(items[1].IsIssued);
    }

    [Fact]   // технічна помилка не маскується під доменну; JsonException зберігається в InnerException
    public async Task LoadAsync_MalformedJson_ThrowsStorageException_WithJsonInner()
    {
        using var file = await TempFile.WriteAsync("""[ {"id": "E-1", "isbn": "X", "year": "рік"} ]""");

        var ex = await Assert.ThrowsAsync<StorageException>(
            () => new JsonCatalogImporter().LoadAsync(file.Path));

        Assert.IsAssignableFrom<System.Text.Json.JsonException>(ex.InnerException);
    }

    [Fact]
    public async Task LoadAsync_MissingFile_ThrowsFileNotFound_NotDomainException()
    {
        string path = Path.Combine(Path.GetTempPath(), $"crossapp-missing-{Guid.NewGuid():N}.json");

        await Assert.ThrowsAsync<FileNotFoundException>(() => new JsonCatalogImporter().LoadAsync(path));
    }

    [Fact]   // ідемпотентність + подія на кожен доданий запис; диск не потрібен
    public async Task ImportAsync_AddsOnlyNewIds_AndRaisesEventPerAdded()
    {
        var store = new InMemoryBookStore([BookCopy.Create("E-2", "978-966-14-8350-6")]);
        var service = new LendingService(store);
        var events = new List<LibraryChangedEventArgs>();
        service.Changed += (_, e) => events.Add(e);
        var importer = new FakeImporter(
        [
            BookCopy.Create("E-1", "978-617-679-195-8"),
            BookCopy.Create("E-2", "978-966-14-8350-6"),
            BookCopy.Create("E-3", "978-617-679-512-3"),
        ]);

        int first = await service.ImportAsync(importer, "fake.json");
        int second = await service.ImportAsync(importer, "fake.json");

        Assert.Equal((2, 0), (first, second));
        Assert.Equal(["E-1", "E-3"], events.Select(e => e.CopyId));
        Assert.All(events, e => Assert.Equal(LibraryChangeKind.BookAdded, e.Kind));
        Assert.Equal(3, store.List().Count);
    }

    [Fact]
    public async Task ImportAsync_WhenImporterRejectsData_StoreStaysUnchanged()
    {
        var store = new InMemoryBookStore(TestData.Items());
        var service = new LendingService(store);

        await Assert.ThrowsAsync<DomainException>(() => service.ImportAsync(new RejectingImporter(), "bad.json"));

        Assert.Equal(TestData.Items().Count, store.List().Count);
    }

    [Fact]   // додаткове 3: IProgress<int> — відсотки зростають і закінчуються на 100
    public async Task ImportAsync_ReportsProgress_UpTo100()
    {
        var service = new LendingService(new InMemoryBookStore());
        var progress = new RecordingProgress();

        await service.ImportAsync(new FakeImporter(TestData.Items()), "fake.json", progress);

        Assert.Equal(100, progress.Values[^1]);
        Assert.Equal(progress.Values.Order(), progress.Values);
        Assert.Equal(TestData.Items().Count, progress.Values.Count);
    }

    [Fact]   // додаткове 2: зв'язані токени — доводимо, що спрацював саме таймаут
    public async Task RunWithTimeout_WhenImportHangs_CancelsBecauseOfTimeout()
    {
        using var user = new CancellationTokenSource();
        var service = new LendingService(new InMemoryBookStore());

        var ex = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            TimeoutRunner.RunAsync(ct => service.ImportAsync(new HangingImporter(), "slow.json", ct),
                                   TimeSpan.FromMilliseconds(50), user.Token));

        Assert.IsType<TimeoutException>(ex.InnerException);
        Assert.False(user.IsCancellationRequested);
    }

    [Fact]   // ...а скасування користувачем таймаутом не вважається
    public async Task RunWithTimeout_WhenUserCancels_IsNotReportedAsTimeout()
    {
        using var user = new CancellationTokenSource();
        var service = new LendingService(new InMemoryBookStore());

        var task = TimeoutRunner.RunAsync(ct => service.ImportAsync(new HangingImporter(), "slow.json", ct),
                                          TimeSpan.FromMinutes(5), user.Token);
        await user.CancelAsync();
        var ex = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);

        Assert.Null(ex.InnerException as TimeoutException);
        Assert.True(user.IsCancellationRequested);
    }

    [Fact]   // додаткове 1: IAsyncEnumerable + await foreach + [EnumeratorCancellation]
    public async Task StreamAsync_YieldsRecords_AndStopsOnCancellation()
    {
        using var file = await TempFile.WriteAsync(ValidJson);
        using var cts = new CancellationTokenSource();
        var received = new List<string>();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            // токен передається через WithCancellation — потрапляє в параметр з [EnumeratorCancellation]
            await foreach (var copy in new JsonCatalogImporter().StreamAsync(file.Path).WithCancellation(cts.Token))
            {
                received.Add(copy.Id);
                await cts.CancelAsync();
            }
        });

        Assert.Equal(["E-1"], received);
    }

    [Fact]
    public async Task ImportStreamAsync_InvalidRecordMidway_KeepsAlreadyAddedRecords()
    {
        using var file = await TempFile.WriteAsync("""
            [
              {"id": "E-1", "isbn": "978-617-679-195-8"},
              {"id": "E-2", "isbn": "978-966-14-8350-6", "year": 2200},
              {"id": "E-3", "isbn": "978-617-679-512-3"}
            ]
            """);
        var store = new InMemoryBookStore();
        var service = new LendingService(store);

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => service.ImportStreamAsync(new JsonCatalogImporter().StreamAsync(file.Path)));

        Assert.StartsWith("Запис 2 (id E-2): Рік видання", ex.Message);
        Assert.Equal(["E-1"], store.List().Select(c => c.Id));
    }
}
