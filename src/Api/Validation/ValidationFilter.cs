using FluentValidation;

namespace Api.Validation;

/// <summary>
/// Endpoint filter: знаходить серед аргументів обробника параметр типу T, перевіряє його
/// IValidator&lt;T&gt; з DI і при помилках повертає 400 ValidationProblemDetails —
/// обробник маршруту навіть не викликається. Підключення: .AddEndpointFilter&lt;ValidationFilter&lt;T&gt;&gt;().
/// </summary>
public sealed class ValidationFilter<T>(IValidator<T> validator) : IEndpointFilter where T : class
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var argument = context.Arguments.OfType<T>().FirstOrDefault();
        if (argument is null)
            // тіло не прийшло зовсім (null) — так само відповідь 400, а не NullReferenceException → 500
            return TypedResults.ValidationProblem(
                new Dictionary<string, string[]> { ["body"] = ["Тіло запиту обов'язкове."] });

        var result = await validator.ValidateAsync(argument, context.HttpContext.RequestAborted);
        if (!result.IsValid)
            return TypedResults.ValidationProblem(result.ToDictionary());

        return await next(context);
    }
}
