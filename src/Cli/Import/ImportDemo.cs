using System.Runtime.CompilerServices;
using System.Text.Json;
using Core;
using Core.Domain;

namespace Cli.Import;

/// <summary>Допоміжні засоби для демонстрації скасування (лабораторна 8).</summary>
public static class ImportDemo
{
    /// <summary>
    /// Імітація повільного джерела (мережа, повільний диск): між записами чекає delay.
    /// Токен передається і в Task.Delay, і далі в джерело через WithCancellation —
    /// тому Ctrl+C або таймаут перериває очікування одразу, а не після чергового запису.
    /// </summary>
    public static async IAsyncEnumerable<BookCopy> Throttle(IAsyncEnumerable<BookCopy> source, TimeSpan delay,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        var number = 0;
        await foreach (var copy in source.WithCancellation(ct))
        {
            if (delay > TimeSpan.Zero) await Task.Delay(delay, ct);
            Console.WriteLine($"  ← запис {++number,3}: {copy}");
            yield return copy;
        }
    }

    /// <summary>
    /// Створює у Path.GetTempPath() великий JSON-каталог (асинхронний запис, useAsync: true).
    /// Викликач зобов'язаний видалити файл у finally.
    /// </summary>
    public static async Task<string> WriteBigCatalogAsync(int count, CancellationToken ct)
    {
        string path = Path.Combine(Path.GetTempPath(), $"crossapp-big-{Guid.NewGuid():N}.json");
        var dtos = SampleData.Generate(count).Select(c => c.ToDto());
        await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write,
                                                FileShare.None, bufferSize: 81920, useAsync: true);
        await JsonSerializer.SerializeAsync(stream, dtos, cancellationToken: ct);
        return path;
    }
}
