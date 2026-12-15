using System.Net.Http.Json;
using System.Text.Json;
using Core.Abstractions;
using Core.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Api.Tests;

/// <summary>
/// Api у пам'яті процесу тесту (TestServer, без реального порту).
/// Кожен екземпляр — окремий контейнер DI, отже власний Singleton-каталог із SampleData.
/// </summary>
public sealed class ApiFactory(string environment = "Development", ICatalogStore? store = null)
    : WebApplicationFactory<Program>
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        if (store is not null)
            builder.ConfigureTestServices(services =>
                services.Replace(ServiceDescriptor.Singleton(store)));
    }

    private static int _isbnCounter;

    /// <summary>Унікальний ISBN-13 (13 цифр) для кожного виклику — тести не заважають один одному.</summary>
    public static string NewIsbn() => $"979{Interlocked.Increment(ref _isbnCounter) + Random.Shared.Next(1_000_000):D10}";

    public static object ValidBook(string? isbn = null, string title = "Тестова книга", int copies = 2) => new
    {
        isbn = isbn ?? NewIsbn(),
        title,
        author = "Тестовий Автор",
        year = 2020,
        copies
    };
}

/// <summary>Сховище, що завжди падає з «секретним» текстом — перевірка, що він не доходить до клієнта.</summary>
public sealed class ThrowingStore : ICatalogStore
{
    public const string Secret = "connection to /Users/secret/db.sqlite failed";

    private static T Boom<T>() => throw new InvalidOperationException(Secret);

    public Task<IReadOnlyList<Book>> ListAsync(CancellationToken ct = default) => Boom<Task<IReadOnlyList<Book>>>();
    public Task<Book?> GetByIdAsync(string id, CancellationToken ct = default) => Boom<Task<Book?>>();
    public Task AddAsync(Book book, CancellationToken ct = default) => Boom<Task>();
    public Task<bool> UpdateAsync(Book book, CancellationToken ct = default) => Boom<Task<bool>>();
    public Task<bool> RemoveAsync(string id, CancellationToken ct = default) => Boom<Task<bool>>();
}

internal static class HttpExtensions
{
    public static async Task<JsonElement> ReadJsonAsync(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(ApiFactory.Json);
}
