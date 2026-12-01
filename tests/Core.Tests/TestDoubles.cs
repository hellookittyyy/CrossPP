using Core.Abstractions;
using Core.Domain;

namespace Core.Tests;

/// <summary>Імпортер у пам'яті: повертає готовий список, диск не чіпає.</summary>
internal sealed class FakeImporter(IReadOnlyList<BookCopy> items) : ICatalogImporter
{
    public int Calls { get; private set; }

    public Task<IReadOnlyList<BookCopy>> LoadAsync(string path, CancellationToken ct = default)
    {
        Calls++;
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(items);
    }
}

/// <summary>«Зависле» джерело: завершується лише через скасування токена.</summary>
internal sealed class HangingImporter : ICatalogImporter
{
    public async Task<IReadOnlyList<BookCopy>> LoadAsync(string path, CancellationToken ct = default)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, ct);
        return [];
    }
}

/// <summary>Імпортер, що відхиляє дані доменною помилкою.</summary>
internal sealed class RejectingImporter : ICatalogImporter
{
    public Task<IReadOnlyList<BookCopy>> LoadAsync(string path, CancellationToken ct = default) =>
        Task.FromException<IReadOnlyList<BookCopy>>(new DomainException("Запис 2: ISBN не може бути порожнім"));
}

/// <summary>Синхронний збирач прогресу (Progress&lt;T&gt; викликав би обробник асинхронно).</summary>
internal sealed class RecordingProgress : IProgress<int>
{
    public List<int> Values { get; } = [];
    public void Report(int value) => Values.Add(value);
}

/// <summary>Тимчасовий файл у Path.GetTempPath(), що видаляється в Dispose (тобто у finally).</summary>
internal sealed class TempFile : IDisposable
{
    public string Path { get; } =
        System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"crossapp-test-{Guid.NewGuid():N}.json");

    public static async Task<TempFile> WriteAsync(string content)
    {
        var file = new TempFile();
        await File.WriteAllTextAsync(file.Path, content);
        return file;
    }

    public void Dispose()
    {
        if (File.Exists(Path)) File.Delete(Path);
    }
}
