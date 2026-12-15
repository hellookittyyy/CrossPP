using System.Net;
using System.Text.Json;

namespace Api.Tests;

/// <summary>OpenAPI/Scalar лише в Development і відсутність внутрішніх деталей у відповіді 500.</summary>
public sealed class InfrastructureTests
{
    [Fact]
    public async Task Development_OpenApiDocument_DescribesAllFiveBookRoutes()
    {
        using var factory = new ApiFactory("Development");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var paths = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("paths");
        var operations = paths.EnumerateObject()
            .Where(p => p.Name.StartsWith("/api/books"))
            .SelectMany(p => p.Value.EnumerateObject().Select(m => $"{m.Name.ToUpperInvariant()} {p.Name}"))
            .Order()
            .ToArray();

        Assert.Equal(
            ["DELETE /api/books/{id}", "GET /api/books", "GET /api/books/{id}", "POST /api/books", "PUT /api/books/{id}"],
            operations);

        // коди відповідей узяті з Results<...> / Produces*
        var post = paths.GetProperty("/api/books").GetProperty("post").GetProperty("responses");
        Assert.True(post.TryGetProperty("201", out _));
        Assert.True(post.TryGetProperty("400", out _));
        Assert.True(post.TryGetProperty("409", out _));
    }

    [Fact]
    public async Task Development_ScalarUi_IsAvailable()
    {
        using var factory = new ApiFactory("Development");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/scalar/v1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("text/html", response.Content.Headers.ContentType?.ToString());
    }

    [Theory]
    [InlineData("/openapi/v1.json")]
    [InlineData("/scalar/v1")]
    public async Task Production_OpenApiAndScalar_AreNotExposed(string path)
    {
        using var factory = new ApiFactory("Production");
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/books")).StatusCode);   // сам API працює
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task UnexpectedException_Returns500ProblemDetails_WithoutStackTraceOrPaths(string environment)
    {
        using var factory = new ApiFactory(environment, new ThrowingStore());
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/books/b-001");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Exception", raw);
        Assert.DoesNotContain(ThrowingStore.Secret, raw);
        Assert.DoesNotContain("/Users/", raw);
        Assert.DoesNotContain(" at ", raw);
        var json = JsonDocument.Parse(raw).RootElement;
        Assert.Equal(500, json.GetProperty("status").GetInt32());
        Assert.True(json.TryGetProperty("traceId", out _));
    }
}
