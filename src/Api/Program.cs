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

builder.Services.AddExceptionHandler<BadRequestExceptionHandler>();   
builder.Services.AddExceptionHandler<DomainExceptionHandler>();      
builder.Services.AddExceptionHandler<UnhandledExceptionHandler>();    

builder.Services.Configure<RouteHandlerOptions>(o => o.ThrowOnBadRequest = true);

builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping);

var seed = builder.Configuration.GetValue("Catalog:SeedSampleData", defaultValue: true);
builder.Services.AddSingleton<ICatalogStore>(_ => new InMemoryCatalogStore(seed ? SampleData.Books() : null));
builder.Services.AddScoped<CatalogService>();
builder.Services.AddSingleton<IValidator<SaveBookRequest>, SaveBookRequestValidator>();

var app = builder.Build();

app.UseExceptionHandler();   
app.UseStatusCodePages();    

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                   
    app.MapScalarApiReference(options =>  
        options.WithTitle("CrossApp Library API")
               .SortTagsAlphabetically()      
               .ExpandAllTags());             // усі п'ять маршрутів видно одразу
}

app.MapGet("/health", () => TypedResults.Ok(new HealthResponse("ok")))
   .WithTags("Service")
   .WithSummary("Перевірка, що сервіс живий");

app.MapBooks();

app.Run();
public partial class Program;
