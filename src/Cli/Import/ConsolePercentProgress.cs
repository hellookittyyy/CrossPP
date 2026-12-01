namespace Cli.Import;

/// <summary>
/// Додаткове завдання 3: підписник IProgress&lt;int&gt;, що малює відсотки в одному рядку.
/// Свідомо не Progress&lt;T&gt;: у консолі без SynchronizationContext він викликає обробник
/// у пулі потоків асинхронно, і «100%» могло б надрукуватися вже після «Імпортовано записів».
/// Тут Report виконується синхронно в потоці імпорту — порядок рядків гарантований.
/// </summary>
public sealed class ConsolePercentProgress : IProgress<int>
{
    private const int Width = 30;
    private bool _drawn;

    public void Report(int value)
    {
        int percent = Math.Clamp(value, 0, 100);
        int filled = percent * Width / 100;
        Console.Write($"\r  Імпорт: [{new string('#', filled)}{new string('.', Width - filled)}] {percent,3}%");
        _drawn = true;
    }

    /// <summary>Завершує рядок прогресу, щоб наступний вивід почався з нового рядка.</summary>
    public void Finish()
    {
        if (!_drawn) return;
        Console.WriteLine();
        _drawn = false;
    }
}
