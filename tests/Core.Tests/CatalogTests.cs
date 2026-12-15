using Core;
using Core.Domain;
using Core.Services;
using Core.Storage;

namespace Core.Tests;

/// <summary>ЛР10: доменна сутність Book, потокобезпечне InMemoryCatalogStore, CatalogService.</summary>
public sealed class CatalogTests
{
    private static Book NewBook(string id, string isbn = "978-0-00-000001-0", string title = "Назва",
                                string author = "Автор", int year = 2000, int copies = 1) =>
        Book.Create(id, isbn, title, author, year, copies);

    // ---------- Book ----------

    [Fact]
    public void Create_TrimsAndNormalizesIsbn()
    {
        var book = Book.Create(" b-1 ", " 978-0-306-40615-x ", "  Кобзар ", " Шевченко ", 1840, 3);

        Assert.Equal("b-1", book.Id);
        Assert.Equal("978-0-306-40615-X", book.Isbn);
        Assert.Equal("Кобзар", book.Title);
        Assert.Equal("Шевченко", book.Author);
    }

    [Theory]
    [InlineData("", "isbn", "t", "a", 2000, 1)]
    [InlineData("id", " ", "t", "a", 2000, 1)]
    [InlineData("id", "isbn", "", "a", 2000, 1)]
    [InlineData("id", "isbn", "t", "", 2000, 1)]
    [InlineData("id", "isbn", "t", "a", 1449, 1)]
    [InlineData("id", "isbn", "t", "a", 2000, -1)]
    public void Create_InvalidData_Throws(string id, string isbn, string title, string author, int year, int copies)
    {
        Assert.ThrowsAny<ArgumentException>(() => Book.Create(id, isbn, title, author, year, copies));
    }

    [Fact]
    public void Create_TitleLongerThanLimit_Throws()
    {
        Assert.Throws<ArgumentException>(() => NewBook("b", title: new string('x', Book.TitleMaxLength + 1)));
    }

    [Fact]
    public void Create_FutureYear_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NewBook("b", year: DateTime.Today.Year + 1));
    }

    // ---------- InMemoryCatalogStore ----------

    [Fact]
    public async Task Store_CrudRoundTrip_IdIgnoresCase()
    {
        var store = new InMemoryCatalogStore();
        await store.AddAsync(NewBook("B-1"));

        Assert.NotNull(await store.GetByIdAsync("b-1"));
        Assert.True(await store.UpdateAsync(NewBook("B-1", title: "Нова")));
        Assert.Equal("Нова", (await store.GetByIdAsync("B-1"))!.Title);
        Assert.True(await store.RemoveAsync("b-1"));
        Assert.Null(await store.GetByIdAsync("B-1"));
        Assert.False(await store.RemoveAsync("B-1"));
    }

    [Fact]
    public async Task Store_UpdateMissing_ReturnsFalse()
    {
        var store = new InMemoryCatalogStore();
        Assert.False(await store.UpdateAsync(NewBook("ghost")));
        Assert.Empty(await store.ListAsync());
    }

    [Fact]
    public async Task Store_DuplicateIdOrIsbn_ThrowsDomainException()
    {
        var store = new InMemoryCatalogStore([NewBook("b-1", isbn: "111")]);

        await Assert.ThrowsAsync<DomainException>(() => store.AddAsync(NewBook("B-1", isbn: "222")));
        await Assert.ThrowsAsync<DomainException>(() => store.AddAsync(NewBook("b-2", isbn: "111")));
    }

    [Fact]
    public async Task Store_UpdateToIsbnOfAnotherBook_ThrowsAndKeepsState()
    {
        var store = new InMemoryCatalogStore([NewBook("b-1", isbn: "111"), NewBook("b-2", isbn: "222")]);

        await Assert.ThrowsAsync<DomainException>(() => store.UpdateAsync(NewBook("b-2", isbn: "111")));
        Assert.Equal("222", (await store.GetByIdAsync("b-2"))!.Isbn);
        Assert.True(await store.UpdateAsync(NewBook("b-1", isbn: "111", copies: 9)));   // свій ISBN — можна
    }

    [Fact]
    public async Task Store_ConcurrentAddsWithSameIsbn_ExactlyOneWins()
    {
        var store = new InMemoryCatalogStore();
        var results = await Task.WhenAll(Enumerable.Range(0, 200).Select(i => Task.Run(async () =>
        {
            try { await store.AddAsync(NewBook($"b-{i}", isbn: "same")); return true; }
            catch (DomainException) { return false; }
        })));

        Assert.Equal(1, results.Count(ok => ok));
        Assert.Single(await store.ListAsync());
    }

    [Fact]
    public async Task Store_ConcurrentAddsAndReads_LoseNothing()
    {
        var store = new InMemoryCatalogStore();
        var writers = Enumerable.Range(0, 500).Select(i => Task.Run(() => store.AddAsync(NewBook($"b-{i}", isbn: $"isbn-{i}"))));
        var readers = Enumerable.Range(0, 100).Select(_ => Task.Run(() => store.ListAsync()));

        await Task.WhenAll(writers.Concat<Task>(readers));

        Assert.Equal(500, (await store.ListAsync()).Count);
    }

    [Fact]
    public async Task Store_CancelledToken_Throws()
    {
        var store = new InMemoryCatalogStore();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.ListAsync(cts.Token));
    }

    // ---------- CatalogService ----------

    [Fact]
    public void SampleBooks_GroupCopiesByIsbn()
    {
        var books = SampleData.Books();

        Assert.Equal(16, books.Count);
        Assert.Equal(SampleData.BookCopies().Count, books.Sum(b => b.Copies));
        Assert.Equal(3, books.Single(b => b.Title == "Кобзар").Copies);
        Assert.Equal(books.Count, books.Select(b => b.Isbn).Distinct().Count());
    }

    [Fact]
    public async Task Search_ByAuthor_IgnoresCase_AndCountsTotal()
    {
        var service = new CatalogService(new InMemoryCatalogStore(SampleData.Books()));

        var result = await service.SearchAsync(author: "КОЦЮБИНСЬКИЙ", pageSize: 2);

        Assert.Equal(3, result.Total);
        Assert.Equal(2, result.Items.Count);
        Assert.All(result.Items, b => Assert.Contains("Коцюбинський", b.Author));
    }

    [Fact]
    public async Task Search_Pages_AreStableAndDisjoint()
    {
        var service = new CatalogService(new InMemoryCatalogStore(SampleData.Books()));

        var pages = new List<Book>();
        for (var p = 1; p <= 4; p++)
            pages.AddRange((await service.SearchAsync(page: p, pageSize: 5)).Items);

        Assert.Equal(16, pages.Count);
        Assert.Equal(16, pages.Select(b => b.Id).Distinct().Count());
        Assert.Empty((await service.SearchAsync(page: 5, pageSize: 5)).Items);
    }

    [Fact]
    public async Task Search_ByText_MatchesTitleAuthorOrIsbn()
    {
        var service = new CatalogService(new InMemoryCatalogStore(SampleData.Books()));

        Assert.Equal("Енеїда", Assert.Single((await service.SearchAsync(search: "енеї")).Items).Title);
        Assert.Equal("Собор", Assert.Single((await service.SearchAsync(search: "966-03-9296")).Items).Title);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 0)]
    [InlineData(1, CatalogService.MaxPageSize + 1)]
    public async Task Search_InvalidPaging_Throws(int page, int pageSize)
    {
        var service = new CatalogService(new InMemoryCatalogStore());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.SearchAsync(page: page, pageSize: pageSize));
    }
}
