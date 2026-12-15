using Core;
using Core.Abstractions;
using Core.Storage;

namespace Cli;

/// <summary>
/// Вибір реалізації сховища. Шлях до файлу більше не вгадується за поточним каталогом:
/// його обчислює конфігурація (Storage:DataPath + Storage:FileName або CROSSAPP_DATA_PATH).
/// </summary>
public static class StoreFactory
{
    public static IBookStore Create(string[] args, string dataFile) =>
        args.Contains("--file")
            ? new FileBookStore(dataFile)
            : new InMemoryBookStore(SampleData.BookCopies());

    /// <summary>Каталог демонстраційних вхідних файлів поруч зі збіркою (bin/.../samples).</summary>
    public static string SamplesDirectory => Path.Combine(AppContext.BaseDirectory, "samples");

    public static string Sample(string fileName) => Path.Combine(SamplesDirectory, fileName);

    /// <summary>
    /// Шлях, який ввів користувач, — відносно його поточного каталогу (так поводяться всі CLI).
    /// Якщо там файлу немає, а файл з таким ім'ям є серед демо-файлів, — береться він:
    /// «data/sample.csv» працює і з кореня solution, і з src/Cli.
    /// </summary>
    public static string ResolveInput(string path)
    {
        string full = Path.GetFullPath(path);
        if (File.Exists(full) || Path.IsPathRooted(path)) return full;
        string sample = Sample(Path.GetFileName(path));
        return File.Exists(sample) ? sample : full;
    }
}
