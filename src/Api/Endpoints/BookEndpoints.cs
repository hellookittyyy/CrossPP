using System.Security.Cryptography;
using Api.Contracts;
using Api.Validation;
using Core.Abstractions;
using Core.Services;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.OpenApi;

namespace Api.Endpoints;

/// <summary>
/// П'ять CRUD-маршрутів варіанта «Бібліотека» під /api/books.
/// Сховище (ICatalogStore) і сервіс приходять параметрами делегата з DI, а не через статичне поле.
/// Results&lt;...&gt; перелічує всі можливі відповіді — компілятор перевіряє, що інших немає,
/// а OpenAPI бачить їх без ручних атрибутів.
/// </summary>
public static class BookEndpoints
{
    public const string GetByIdRoute = "GetBookById";

    public static RouteGroupBuilder MapBooks(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/books").WithTags("Books");

        // 1. GET /api/books?author=&search=&page=&pageSize=  →  { items, total, page, pageSize }
        group.MapGet("/", async Task<Results<Ok<PagedResponse<BookDto>>, ValidationProblem>> (
                CatalogService catalog, CancellationToken ct,
                string? author = null, string? search = null,
                int page = 1, int pageSize = CatalogService.DefaultPageSize) =>
            {
                var errors = new Dictionary<string, string[]>();
                if (page < 1) errors["page"] = ["Номер сторінки починається з 1."];
                if (pageSize is < 1 or > CatalogService.MaxPageSize)
                    errors["pageSize"] = [$"Розмір сторінки — від 1 до {CatalogService.MaxPageSize}."];
                if (errors.Count > 0) return TypedResults.ValidationProblem(errors);

                var result = await catalog.SearchAsync(author, search, page, pageSize, ct);
                return TypedResults.Ok(new PagedResponse<BookDto>(
                    result.Items.Select(b => b.ToDto()).ToList(), result.Total, result.Page, result.PageSize));
            })
            .WithName("ListBooks")
            .WithSummary("Список книг з фільтрами і пагінацією")
            .AddOpenApiOperationTransformer((operation, _, _) =>
            {
                // .WithOpenApi() у .NET 10 застарів (ASPDEPR002) — описи параметрів додаємо трансформером
                var descriptions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["author"] = "Частина імені автора, без урахування регістру (варіант: GET /api/books?author=...).",
                    ["search"] = "Пошук у назві, авторі або ISBN.",
                    ["page"] = "Номер сторінки, від 1.",
                    ["pageSize"] = $"Розмір сторінки, 1–{CatalogService.MaxPageSize}."
                };
                foreach (var p in operation.Parameters?.OfType<OpenApiParameter>() ?? [])
                    if (p.Name is { } name && descriptions.TryGetValue(name, out var text))
                        p.Description = text;
                return Task.CompletedTask;
            });

        // 2. GET /api/books/{id}
        group.MapGet("/{id}", async Task<Results<Ok<BookDto>, NotFound>> (
                string id, ICatalogStore store, CancellationToken ct) =>
                await store.GetByIdAsync(id, ct) is { } found
                    ? TypedResults.Ok(found.ToDto())
                    : TypedResults.NotFound())
            .WithName(GetByIdRoute)
            .WithSummary("Книга за id");

        // 3. POST /api/books  →  201 Created + Location
        group.MapPost("/", async Task<Created<BookDto>> (
                SaveBookRequest request, ICatalogStore store, CancellationToken ct) =>
            {
                var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant();
                var created = request.ToDomain(id);
                await store.AddAsync(created, ct);            // дубль ISBN → DomainException → 409
                return TypedResults.Created($"/api/books/{created.Id}", created.ToDto());
            })
            .AddEndpointFilter<ValidationFilter<SaveBookRequest>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("CreateBook")
            .WithSummary("Додати книгу");

        // 4. PUT /api/books/{id}  →  повна заміна, 200 з новим станом
        group.MapPut("/{id}", async Task<Results<Ok<BookDto>, NotFound>> (
                string id, SaveBookRequest request, ICatalogStore store, CancellationToken ct) =>
            {
                var existing = await store.GetByIdAsync(id, ct);
                if (existing is null) return TypedResults.NotFound();

                // PUT замінює стан: get-only поля не мутуємо, створюємо валідний Book з тим самим id
                var replacement = request.ToDomain(existing.Id);
                return await store.UpdateAsync(replacement, ct)
                    ? TypedResults.Ok(replacement.ToDto())
                    : TypedResults.NotFound();              // книгу видалили між читанням і записом
            })
            .AddEndpointFilter<ValidationFilter<SaveBookRequest>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithName("ReplaceBook")
            .WithSummary("Повністю замінити книгу");

        // 5. DELETE /api/books/{id}  →  204
        group.MapDelete("/{id}", async Task<Results<NoContent, NotFound>> (
                string id, ICatalogStore store, CancellationToken ct) =>
                await store.RemoveAsync(id, ct)
                    ? TypedResults.NoContent()
                    : TypedResults.NotFound())
            .WithName("DeleteBook")
            .WithSummary("Видалити книгу");

        return group;
    }
}
