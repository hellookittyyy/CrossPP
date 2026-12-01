using System.Runtime.CompilerServices;
using System.Text.Json;
using Core.Abstractions;
using Core.Domain;
using Core.Dto;

namespace Core.Storage;

/// <summary>
/// Імпорт каталогу видань із JSON-масиву BookCopyDto.
/// Справжній асинхронний ввід-вивід: FileStream(useAsync: true) + DeserializeAsync, без Task.Run.
/// </summary>
public sealed class JsonCatalogImporter : ICatalogImporter, ICatalogStreamImporter
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public async Task<IReadOnlyList<BookCopy>> LoadAsync(string path, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ct.ThrowIfCancellationRequested();          // скасований токен — навіть не відкриваємо файл

        await using var stream = OpenRead(path);
        List<BookCopyDto?> dtos;
        try
        {
            dtos = await JsonSerializer.DeserializeAsync<List<BookCopyDto?>>(stream, Options, ct)
                   ?? throw new DomainException($"Файл {Path.GetFileName(path)} не містить списку.");
        }
        catch (JsonException ex)
        {
            throw BadJson(path, ex);
        }

        var result = new List<BookCopy>(dtos.Count);
        for (var i = 0; i < dtos.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            result.Add(ToDomain(dtos[i], i + 1));
        }
        return result;
    }

    public async IAsyncEnumerable<BookCopy> StreamAsync(string path,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ct.ThrowIfCancellationRequested();

        await using var stream = OpenRead(path);
        await using var records = JsonSerializer
            .DeserializeAsyncEnumerable<BookCopyDto?>(stream, Options, ct)
            .GetAsyncEnumerator(ct);

        var number = 0;
        while (true)
        {
            bool hasNext;
            try
            {
                hasNext = await records.MoveNextAsync();
            }
            catch (JsonException ex)   // yield return не можна ставити всередині try/catch — тому ручний MoveNextAsync
            {
                throw BadJson(path, ex);
            }
            if (!hasNext) yield break;

            ct.ThrowIfCancellationRequested();
            yield return ToDomain(records.Current, ++number);
        }
    }

    private static FileStream OpenRead(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 4096, useAsync: true);

    private static BookCopy ToDomain(BookCopyDto? dto, int number)
    {
        if (dto is null)
            throw new DomainException($"Запис {number}: порожній запис (null).");
        try
        {
            return BookCopy.FromDto(dto);
        }
        catch (ArgumentException ex)   // інваріант BookCopy.Create → бізнес-помилка даних із номером запису
        {
            string id = string.IsNullOrWhiteSpace(dto.Id) ? "" : $" (id {dto.Id})";
            throw new DomainException($"Запис {number}{id}: {Describe(ex)}", ex);
        }
    }

    private static string Describe(ArgumentException ex)
    {
        string text = ex.Message.Split('\n')[0].TrimEnd();
        return ex.ParamName is { } p ? text.Replace($" (Parameter '{p}')", "") : text;
    }

    private static StorageException BadJson(string path, JsonException ex) =>
        new($"Файл {Path.GetFileName(path)} не є коректним JSON-масивом примірників " +
            $"(рядок {ex.LineNumber + 1}, позиція {ex.BytePositionInLine}).", ex);
}
