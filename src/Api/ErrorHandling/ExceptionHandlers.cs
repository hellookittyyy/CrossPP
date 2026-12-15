using System.Text.Json;
using Core;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Api.ErrorHandling;

/// <summary>
/// Додаткове завдання 3: DomainException → 409 Conflict окремим обробником.
/// Повідомлення доменних винятків пишемо самі й вони призначені користувачу
/// («Книга з ISBN … уже є в каталозі»), тому їх можна показати в detail.
/// ArgumentException з фабрики Book.Create (інваріант, який пройшов повз валідатор) → 400.
/// </summary>
public sealed class DomainExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        (int status, string title)? mapped = exception switch
        {
            DomainException => (StatusCodes.Status409Conflict, "Конфлікт із поточним станом каталогу."),
            ArgumentException => (StatusCodes.Status400BadRequest, "Дані порушують правила доменної моделі."),
            _ => null
        };
        if (mapped is not { } m) return false;

        http.Response.StatusCode = m.status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = new ProblemDetails
            {
                Status = m.status,
                Title = m.title,
                Detail = exception is ArgumentException arg ? Describe(arg) : exception.Message
            }
        });
    }

    /// <summary>Текст без технічного хвоста « (Parameter 'x')» та «Actual value was …».</summary>
    private static string Describe(ArgumentException ex) =>
        ex.Message.Split(" (Parameter", 2)[0].Split(Environment.NewLine, 2)[0].Trim();
}

/// <summary>
/// Тіло не розібралося (кривий JSON, "year":"abc", порожнє тіло, неправильний Content-Type,
/// "page=abc" у рядку запиту). Minimal API кидає BadHttpRequestException (ThrowOnBadRequest = true),
/// а тут він перетворюється на 400/415 ProblemDetails з нашим повідомленням.
/// Текст внутрішнього винятку назовні не віддаємо — лише JSON-шлях поля ($.year), якщо він є.
/// </summary>
public sealed class BadRequestExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        if (exception is not BadHttpRequestException bad) return false;

        var detail = bad.StatusCode switch
        {
            StatusCodes.Status415UnsupportedMediaType =>
                "Очікується Content-Type: application/json.",
            _ when bad.InnerException is JsonException { Path: { Length: > 0 } path } =>
                $"Тіло запиту не є коректним JSON або поле має неправильний тип (поле {path}).",
            _ when bad.InnerException is JsonException =>
                "Тіло запиту не є коректним JSON.",
            _ when bad.Message.Contains("body", StringComparison.OrdinalIgnoreCase) =>
                "Тіло запиту обов'язкове і має бути JSON-об'єктом.",
            _ => "Некоректний запит: значення параметра маршруту або рядка запиту має неправильний формат."
        };

        http.Response.StatusCode = bad.StatusCode;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = new ProblemDetails
            {
                Status = bad.StatusCode,
                Title = bad.StatusCode == StatusCodes.Status415UnsupportedMediaType
                    ? "Непідтримуваний тип вмісту."
                    : "Запит не вдалося розібрати.",
                Detail = detail
            }
        });
    }
}

/// <summary>
/// Останній рубіж: будь-який неочікуваний виняток → 500 без тексту, типу винятку і stack trace.
/// Деталі йдуть лише в журнал сервера; клієнт отримує traceId, щоб їх можна було знайти.
/// </summary>
public sealed class UnhandledExceptionHandler(IProblemDetailsService problems,
                                              ILogger<UnhandledExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        if (exception is OperationCanceledException && http.RequestAborted.IsCancellationRequested)
        {
            // клієнт сам розірвав з'єднання — відповідати нікому, це не помилка сервера
            http.Response.StatusCode = 499;
            return true;
        }

        logger.LogError(exception, "Необроблений виняток під час {Method} {Path}", http.Request.Method, http.Request.Path);

        http.Response.StatusCode = StatusCodes.Status500InternalServerError;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "Внутрішня помилка сервера.",
                Detail = "Запит не виконано. Повторіть пізніше або зверніться до адміністратора, вказавши traceId."
            }
        });
    }
}
