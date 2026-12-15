using System.Diagnostics;
using System.Text.Encodings.Web;
using Api.Contracts;
using Api.Endpoints;
using Api.ErrorHandling;
using Api.Validation;
using Core;
using Core.Abstractions;
using Core.Services;
using Core.Storage;
using FluentValidation;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// ---- Composition Root: Api — друга точка входу поряд із Cli, обидві використовують той самий Core ----

builder.Services.AddOpenApi(options =>
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Info.Title = "CrossApp Library API";
        document.Info.Version = "v1";
        document.Info.Description = "Каталог видань бібліотеки: CRUD над Core (ЛР10).";
        return Task.CompletedTask;
    }));

// формат помилок RFC 9457; кожна відповідь-помилка отримує traceId і instance
builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = ctx =>
    {
        ctx.ProblemDetails.Instance ??= $"{ctx.HttpContext.Request.Method} {ctx.HttpContext.Request.Path}";
        // 415 Minimal API формує сам (без винятку) — додаємо підказку, як і в інших помилках
        if (ctx.ProblemDetails.Status == StatusCodes.Status415UnsupportedMediaType)
            ctx.ProblemDetails.Detail ??= "Очікується Content-Type: application/json.";
        ctx.ProblemDetails.Extensions["traceId"] = Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier;
    });

// порядок важливий: перший обробник, що повернув true, формує відповідь
builder.Services.AddExceptionHandler<BadRequestExceptionHandler>();   // кривий JSON / тип поля → 400, Content-Type → 415
builder.Services.AddExceptionHandler<DomainExceptionHandler>();       // DomainException → 409
builder.Services.AddExceptionHandler<UnhandledExceptionHandler>();    // решта → 500 без деталей

// помилки зв'язування параметрів завжди йдуть через BadRequestExceptionHandler (і в Production),
// тож клієнт у будь-якому середовищі отримує однаковий ProblemDetails
builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true);

// JSON: camelCase (типово для web); кирилиця, апостроф і тире без \uXXXX — як у CatalogJson (ЛР9).
// Relaxed-екранування безпечне, бо відповіді йдуть як application/json, а не вбудовуються в HTML.
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping);

// Singleton — один каталог на весь час роботи процесу; InMemoryCatalogStore потокобезпечний (lock).
// На тижні 11 тут з'явиться AddDbContext + AddScoped<ICatalogStore, EfCatalogStore>(), маршрути не зміняться.
var seed = builder.Configuration.GetValue("Catalog:SeedSampleData", defaultValue: true);
builder.Services.AddSingleton<ICatalogStore>(_ => new InMemoryCatalogStore(seed ? SampleData.Books() : null));
// Scoped — сервіс без стану, але живе в межах запиту, як майбутній DbContext, від якого він залежатиме
builder.Services.AddScoped<CatalogService>();
// Singleton — валідатор без стану, безпечний для одночасного використання
builder.Services.AddSingleton<IValidator<SaveBookRequest>, SaveBookRequestValidator>();

var app = builder.Build();

app.UseExceptionHandler();   // виняток → ProblemDetails, без stack trace
app.UseStatusCodePages();    // порожні 404/405 → теж ProblemDetails

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                     // /openapi/v1.json
    app.MapScalarApiReference(options =>  // /scalar/v1
        options.WithTitle("CrossApp Library API")
               .SortTagsAlphabetically()      // Books перед Service
               .ExpandAllTags());             // усі п'ять маршрутів видно одразу
}

app.MapGet("/health", () => TypedResults.Ok(new HealthResponse("ok")))
   .WithTags("Service")
   .WithSummary("Перевірка, що сервіс живий");

app.MapBooks();

app.Run();

/// <summary>Потрібен WebApplicationFactory&lt;Program&gt; в tests/Api.Tests.</summary>
public partial class Program;
