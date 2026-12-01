namespace Core.Services;

/// <summary>
/// Додаткове завдання 2: зв'язані токени. Операція отримує один токен, який скасовується
/// або користувачем (Ctrl+C), або таймаутом — залежно від того, що станеться раніше.
/// </summary>
public static class TimeoutRunner
{
    public static async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> operation,
                                            TimeSpan timeout, CancellationToken userToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (timeout <= TimeSpan.Zero && timeout != Timeout.InfiniteTimeSpan)
            throw new ArgumentOutOfRangeException(nameof(timeout), timeout, "Таймаут має бути додатним");

        using var timeoutCts = new CancellationTokenSource(timeout);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(userToken, timeoutCts.Token);
        try
        {
            return await operation(linked.Token);
        }
        catch (OperationCanceledException ex)
            when (timeoutCts.IsCancellationRequested && !userToken.IsCancellationRequested)
        {
            // Скасування лишається скасуванням (OperationCanceledException),
            // а причину видно з InnerException — як у HttpClient.Timeout.
            throw new OperationCanceledException(
                $"Операцію скасовано через таймаут {timeout.TotalSeconds:0.###} с.",
                new TimeoutException($"перевищено таймаут {timeout.TotalSeconds:0.###} с", ex),
                timeoutCts.Token);
        }
    }
}
