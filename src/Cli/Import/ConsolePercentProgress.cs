namespace Cli.Import;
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
