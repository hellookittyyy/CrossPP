using Core.Configuration;
using Core.Domain;
using Core.Services;
using Core.Storage;

namespace Core.Tests;

/// <summary>Лабораторна 9: шляхи, атомарний JSON, імпорт/експорт колекції, перевірка налаштувань.</summary>
public sealed class StorageConfigTests : IDisposable
{
    // окремий тимчасовий каталог на кожен тест; прибирається в Dispose
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"crossapp-lab9-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void ResolveFullPath_RelativeDataPath_CombinesWithBaseDirAndCreatesFolder()
    {
        var options = new StorageOptions { DataPath = "data", FileName = "catalog.json" };

        string full = options.ResolveFullPath(_dir);

        Assert.Equal(Path.Combine(_dir, "data", "catalog.json"), full);
        Assert.True(Directory.Exists(Path.Combine(_dir, "data")));
    }

    [Fact]
    public void ResolveFullPath_RootedDataPath_IgnoresBaseDir()
    {
        string rooted = Path.Combine(_dir, "elsewhere");
        var options = new StorageOptions { DataPath = rooted, FileName = "items.json" };

        string full = options.ResolveFullPath(Path.Combine(_dir, "ignored"));

        Assert.Equal(Path.Combine(rooted, "items.json"), full);
        Assert.False(Directory.Exists(Path.Combine(_dir, "ignored")));
    }

    [Fact]
    public void FileStore_WritesCamelCaseCyrillicJson_AndLeavesNoTmpFile()
    {
        string path = Path.Combine(_dir, "data", "catalog.json");
        var store = new FileBookStore(path);

        store.Add(BookCopy.Create("C-1", "978-966-97166-0-2", title: "Кобзар", author: "Тарас Шевченко", year: 1840));

        string json = File.ReadAllText(path);
        Assert.Contains("\"title\": \"Кобзар\"", json);          // кирилиця як є, ключі camelCase
        Assert.DoesNotContain("\\u04", json);                    // не К...
        Assert.False(File.Exists(path + ".tmp"));                // .tmp перейменовано через File.Move
    }

    [Fact]
    public void FileStore_RoundTrip_SecondInstanceReadsSameData()
    {
        string path = Path.Combine(_dir, "catalog.json");
        var first = new LendingService(new FileBookStore(path));
        first.ImportCollection(TestData.Items());

        var second = new FileBookStore(path);

        Assert.Equal(TestData.Items().Count, second.List().Count);
        Assert.True(second.GetById("T-05")!.IsIssued);
        Assert.Equal(2001, second.GetById("T-01")!.Year);
    }

    [Fact]
    public void FileStore_ReadsLegacyPascalCaseFile()
    {
        Directory.CreateDirectory(_dir);
        string path = Path.Combine(_dir, "old.json");
        File.WriteAllText(path, """[ { "Id": "OLD-1", "Isbn": "978-0-00-000001-0", "IsIssued": true, "Title": "Стара назва" } ]""");

        var copy = new FileBookStore(path).GetById("OLD-1");

        Assert.NotNull(copy);
        Assert.Equal("Стара назва", copy.Title);
    }

    [Fact]
    public void FileStore_MalformedJson_ThrowsStorageExceptionWithJsonInner()
    {
        Directory.CreateDirectory(_dir);
        string path = Path.Combine(_dir, "broken.json");
        File.WriteAllText(path, """[ { "id": "X", "isbn": """);

        var ex = Assert.Throws<StorageException>(() => new FileBookStore(path).List());

        Assert.IsType<System.Text.Json.JsonException>(ex.InnerException, exactMatch: false);
    }

    [Fact]
    public void CatalogJson_ExportThenRead_RestoresWholeCollection()
    {
        string path = Path.Combine(_dir, "export.json");

        int exported = CatalogJson.Export(TestData.Items(), path);
        var restored = CatalogJson.Read(path);

        Assert.Equal(TestData.Items().Count, exported);
        Assert.Equal(TestData.Items().Select(c => c.Id), restored.Select(c => c.Id));
        Assert.Equal(TestData.Items().Select(c => c.IsIssued), restored.Select(c => c.IsIssued));
    }

    [Fact]
    public void CatalogJson_Read_InvalidRecord_ThrowsDomainExceptionWithNumber()
    {
        Directory.CreateDirectory(_dir);
        string path = Path.Combine(_dir, "bad.json");
        File.WriteAllText(path, """[ { "id": "A", "isbn": "1" }, { "id": "B", "isbn": "  " } ]""");

        var ex = Assert.Throws<DomainException>(() => CatalogJson.Read(path));

        Assert.Contains("запис 2", ex.Message);
        Assert.Contains("ISBN", ex.Message);
    }

    [Fact]
    public void CatalogJson_Read_DuplicateIds_Rejected()
    {
        Directory.CreateDirectory(_dir);
        string path = Path.Combine(_dir, "dup.json");
        File.WriteAllText(path, """[ { "id": "A", "isbn": "1" }, { "id": "a", "isbn": "2" } ]""");

        Assert.Throws<DomainException>(() => CatalogJson.Read(path));
    }

    [Fact]
    public void ToEditions_GroupsCopiesByIsbn()
    {
        var editions = CatalogJson.ToEditions(TestData.Items());

        var big = Assert.Single(editions, e => e.Isbn == "ISBN-BIG");
        Assert.Equal(3, big.Copies);
        Assert.Equal(3, big.Available);
        var mid = Assert.Single(editions, e => e.Isbn == "ISBN-MID");
        Assert.Equal(2, mid.Copies);
        Assert.Equal(1, mid.Available);
        Assert.Equal(4, editions.Count);
    }

    [Fact]
    public void ImportCollection_IsIdempotent()
    {
        var service = new LendingService(new InMemoryBookStore());

        int first = service.ImportCollection(TestData.Items());
        int second = service.ImportCollection(TestData.Items());

        Assert.Equal(TestData.Items().Count, first);
        Assert.Equal(0, second);
    }

    [Theory]
    [InlineData("data", "catalog.json", 14, "Information", 0)]
    [InlineData("", "catalog.json", 14, "Debug", 1)]
    [InlineData("data", "sub/catalog.json", 14, "Debug", 1)]
    [InlineData("data", "catalog.json", 0, "Debug", 1)]
    [InlineData("data", "catalog.json", 14, "Loud", 1)]
    public void AppOptions_Validate_ReportsEachProblem(string dataPath, string fileName, int loanDays, string level, int expected)
    {
        var options = new AppOptions
        {
            Storage = new StorageOptions { DataPath = dataPath, FileName = fileName },
            Library = new LibraryOptions { LoanDays = loanDays },
            Logging = new LoggingOptions { MinimumLevel = level }
        };

        Assert.Equal(expected, options.Validate().Count);
    }
}
