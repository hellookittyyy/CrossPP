using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Api.Contracts;

namespace Api.Tests;

/// <summary>Інтеграційні тести на WebApplicationFactory (додаткове завдання 4).</summary>
public sealed class BookEndpointsTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public BookEndpointsTests() => _client = _factory.CreateClient();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    // ---------- обов'язковий сценарій додаткового завдання 4 ----------

    [Fact]
    public async Task Post_Returns201_AndGetByLocationReturns200()
    {
        var post = await _client.PostAsJsonAsync("/api/books", ApiFactory.ValidBook(title: "Intermezzo"));

        Assert.Equal(HttpStatusCode.Created, post.StatusCode);
        Assert.NotNull(post.Headers.Location);
        var created = await post.Content.ReadFromJsonAsync<BookDto>(ApiFactory.Json);
        Assert.NotNull(created);
        Assert.Equal($"/api/books/{created.Id}", post.Headers.Location!.OriginalString);

        var get = await _client.GetAsync(post.Headers.Location);

        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.Equal(created, await get.Content.ReadFromJsonAsync<BookDto>(ApiFactory.Json));
    }

    // ---------- CRUD-цикл (завдання 9) ----------

    [Fact]
    public async Task CreateReadUpdateDelete_ThenGetReturns404()
    {
        var isbn = ApiFactory.NewIsbn();
        var post = await _client.PostAsJsonAsync("/api/books", ApiFactory.ValidBook(isbn, "Стара назва", 1));
        var id = (await post.Content.ReadFromJsonAsync<BookDto>(ApiFactory.Json))!.Id;

        var put = await _client.PutAsJsonAsync($"/api/books/{id}", ApiFactory.ValidBook(isbn, "Нова назва", 5));
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var updated = await put.Content.ReadFromJsonAsync<BookDto>(ApiFactory.Json);
        Assert.Equal(new BookDto(id, isbn, "Нова назва", "Тестовий Автор", 2020, 5), updated);

        var read = await _client.GetFromJsonAsync<BookDto>($"/api/books/{id}", ApiFactory.Json);
        Assert.Equal(updated, read);

        var delete = await _client.DeleteAsync($"/api/books/{id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/books/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"/api/books/{id}")).StatusCode);
    }

    [Fact]
    public async Task Put_IsIdempotent_RepeatGivesSameState()
    {
        var isbn = ApiFactory.NewIsbn();
        var id = (await (await _client.PostAsJsonAsync("/api/books", ApiFactory.ValidBook(isbn)))
            .Content.ReadFromJsonAsync<BookDto>(ApiFactory.Json))!.Id;
        var body = ApiFactory.ValidBook(isbn, "Та сама", 7);

        var first = await (await _client.PutAsJsonAsync($"/api/books/{id}", body)).Content.ReadAsStringAsync();
        var second = await (await _client.PutAsJsonAsync($"/api/books/{id}", body)).Content.ReadAsStringAsync();

        Assert.Equal(first, second);
    }

    [Fact]
    public async Task Post_ResponseUsesDtoContract_CamelCaseAndCyrillic()
    {
        var post = await _client.PostAsJsonAsync("/api/books", ApiFactory.ValidBook(title: "Кобзар (ювілейне)"));
        var raw = await post.Content.ReadAsStringAsync();
        var json = JsonDocument.Parse(raw).RootElement;

        string[] expected = ["id", "isbn", "title", "author", "year", "copies"];
        Assert.Equal(expected, json.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Contains("Кобзар (ювілейне)", raw);   // без \uXXXX
        Assert.Equal(8, json.GetProperty("id").GetString()!.Length);
    }

    [Fact]
    public async Task GetById_Unknown_Returns404ProblemDetails()
    {
        var response = await _client.GetAsync("/api/books/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Put_Unknown_Returns404()
    {
        var response = await _client.PutAsJsonAsync("/api/books/nope", ApiFactory.ValidBook());
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ---------- валідація (завдання 4) ----------

    [Fact]
    public async Task Post_InvalidFields_Returns400WithErrorPerField()
    {
        var response = await _client.PostAsJsonAsync("/api/books",
            new { isbn = "", title = "X", author = "", year = 3000, copies = -1 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var json = await response.ReadJsonAsync();
        Assert.Equal(400, json.GetProperty("status").GetInt32());
        var errors = json.GetProperty("errors");
        Assert.Equal(["Author", "Copies", "Isbn", "Year"],
            errors.EnumerateObject().Select(p => p.Name).Order().ToArray());
        Assert.Equal("ISBN обов'язковий.", errors.GetProperty("Isbn")[0].GetString());
        Assert.Equal("Кількість примірників не може бути від'ємною.", errors.GetProperty("Copies")[0].GetString());
    }

    [Fact]
    public async Task Post_MissingFieldsAndTooLongTitle_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/api/books",
            new { isbn = "123", title = new string('a', 201) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("Isbn", out _));      // не 10/13 цифр
        Assert.True(errors.TryGetProperty("Title", out _));     // > 200
        Assert.True(errors.TryGetProperty("Author", out _));    // відсутнє
        Assert.True(errors.TryGetProperty("Year", out _));      // відсутнє
        Assert.True(errors.TryGetProperty("Copies", out _));    // відсутнє
    }

    [Fact]
    public async Task Put_EmptyTitle_Returns400_AndBookUnchanged()
    {
        var isbn = ApiFactory.NewIsbn();
        var id = (await (await _client.PostAsJsonAsync("/api/books", ApiFactory.ValidBook(isbn, "Оригінал")))
            .Content.ReadFromJsonAsync<BookDto>(ApiFactory.Json))!.Id;

        var put = await _client.PutAsJsonAsync($"/api/books/{id}", ApiFactory.ValidBook(isbn, title: "   "));

        Assert.Equal(HttpStatusCode.BadRequest, put.StatusCode);
        Assert.True((await put.ReadJsonAsync()).GetProperty("errors").TryGetProperty("Title", out _));
        Assert.Equal("Оригінал", (await _client.GetFromJsonAsync<BookDto>($"/api/books/{id}", ApiFactory.Json))!.Title);
    }

    [Theory]
    [InlineData("")]                                                              // порожнє тіло
    [InlineData("null")]                                                          // JSON null
    [InlineData("{\"isbn\":\"9780000000001\",\"title\":\"T\",")]                 // обірваний JSON
    [InlineData("{\"isbn\":\"9780000000001\",\"title\":\"T\",\"author\":\"A\",\"year\":\"abc\",\"copies\":1}")]
    [InlineData("{\"isbn\":\"9780000000001\",\"title\":\"T\",\"author\":\"A\",\"year\":2000,\"copies\":\"abc\"}")]
    [InlineData("[1,2,3]")]                                                       // масив замість об'єкта
    public async Task Post_UnparsableBody_Returns400_Not500_WithoutInternals(string body)
    {
        var response = await _client.PostAsync("/api/books",
            new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Exception", raw);
        Assert.DoesNotContain("   at ", raw);
    }

    [Fact]
    public async Task Post_WithoutJsonContentType_Returns415()
    {
        var response = await _client.PostAsync("/api/books", new StringContent("{}", Encoding.UTF8, "text/plain"));
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    // ---------- 409 (додаткове завдання 3) ----------

    [Fact]
    public async Task Post_DuplicateIsbn_Returns409Conflict()
    {
        var isbn = ApiFactory.NewIsbn();
        Assert.Equal(HttpStatusCode.Created,
            (await _client.PostAsJsonAsync("/api/books", ApiFactory.ValidBook(isbn))).StatusCode);

        var duplicate = await _client.PostAsJsonAsync("/api/books", ApiFactory.ValidBook(isbn.ToLowerInvariant()));

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        var json = await duplicate.ReadJsonAsync();
        Assert.Equal(409, json.GetProperty("status").GetInt32());
        Assert.Contains(isbn, json.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Put_IsbnOfAnotherBook_Returns409()
    {
        var takenIsbn = ApiFactory.NewIsbn();
        await _client.PostAsJsonAsync("/api/books", ApiFactory.ValidBook(takenIsbn));
        var id = (await (await _client.PostAsJsonAsync("/api/books", ApiFactory.ValidBook()))
            .Content.ReadFromJsonAsync<BookDto>(ApiFactory.Json))!.Id;

        var put = await _client.PutAsJsonAsync($"/api/books/{id}", ApiFactory.ValidBook(takenIsbn));

        Assert.Equal(HttpStatusCode.Conflict, put.StatusCode);
    }

    // ---------- пагінація і фільтр за автором (варіант + додаткове завдання 1) ----------

    [Fact]
    public async Task List_ReturnsPagedEnvelope()
    {
        var page = await _client.GetFromJsonAsync<PagedResponse<BookDto>>("/api/books?page=2&pageSize=5", ApiFactory.Json);

        Assert.NotNull(page);
        Assert.Equal(16, page.Total);          // 20 примірників SampleData = 16 різних ISBN
        Assert.Equal(2, page.Page);
        Assert.Equal(5, page.PageSize);
        Assert.Equal(5, page.Items.Count);
    }

    [Fact]
    public async Task List_FilterByAuthor_IgnoresCase()
    {
        var page = await _client.GetFromJsonAsync<PagedResponse<BookDto>>(
            "/api/books?author=" + Uri.EscapeDataString("коцюбинський"), ApiFactory.Json);

        Assert.Equal(3, page!.Total);
        Assert.All(page.Items, b => Assert.Equal("Михайло Коцюбинський", b.Author));
    }

    [Fact]
    public async Task List_Search_FindsByTitleOrIsbn()
    {
        var byTitle = await _client.GetFromJsonAsync<PagedResponse<BookDto>>(
            "/api/books?search=" + Uri.EscapeDataString("собор"), ApiFactory.Json);
        Assert.Equal("Собор", Assert.Single(byTitle!.Items).Title);
        Assert.Equal(2, byTitle.Items[0].Copies);

        var byIsbn = await _client.GetFromJsonAsync<PagedResponse<BookDto>>("/api/books?search=966-97166", ApiFactory.Json);
        Assert.Equal("Кобзар", Assert.Single(byIsbn!.Items).Title);
    }

    [Theory]
    [InlineData("page=0", "page")]
    [InlineData("pageSize=0", "pageSize")]
    [InlineData("pageSize=101", "pageSize")]
    public async Task List_InvalidPaging_Returns400(string query, string field)
    {
        var response = await _client.GetAsync($"/api/books?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task List_NonNumericPage_Returns400()
    {
        var response = await _client.GetAsync("/api/books?page=abc");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Health_ReturnsOk()
    {
        var json = await (await _client.GetAsync("/health")).ReadJsonAsync();
        Assert.Equal("ok", json.GetProperty("status").GetString());
    }
}
