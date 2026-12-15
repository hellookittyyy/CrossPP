namespace Core.Configuration;

/// <summary>
/// Типізовані налаштування застосунку. Звідки взялися значення (appsettings.json,
/// змінні середовища, user-secrets) — справа точки входу (Cli); Core про це не знає.
/// </summary>
public sealed class AppOptions
{
    public StorageOptions Storage { get; init; } = new();
    public LoggingOptions Logging { get; init; } = new();
    public LibraryOptions Library { get; init; } = new();
    public string EnvironmentName { get; init; } = "Development";

    /// <summary>Перевіряє значення після біндингу; повертає зрозумілі повідомлення замість винятків.</summary>
    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(Storage.DataPath))
            errors.Add("Storage:DataPath не може бути порожнім.");
        if (string.IsNullOrWhiteSpace(Storage.FileName))
            errors.Add("Storage:FileName не може бути порожнім.");
        else if (Storage.FileName.IndexOfAny([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]) >= 0
                 || Storage.FileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            errors.Add($"Storage:FileName має бути лише ім'ям файлу без каталогів: '{Storage.FileName}'.");
        if (Library.LoanDays is < 1 or > 365)
            errors.Add($"Library:LoanDays має бути в межах 1–365, отримано {Library.LoanDays}.");
        if (!Enum.TryParse<LogLevel>(Logging.MinimumLevel, ignoreCase: true, out _))
            errors.Add($"Logging:MinimumLevel '{Logging.MinimumLevel}' невідомий; допустимі: {string.Join(", ", Enum.GetNames<LogLevel>())}.");
        return errors;
    }
}

public sealed class StorageOptions
{
    /// <summary>Каталог даних: відносний (від базового каталогу) або абсолютний.</summary>
    public string DataPath { get; init; } = "data";

    public string FileName { get; init; } = "catalog.json";

    /// <summary>
    /// true — відносний DataPath відраховується від LocalApplicationData/CrossApp
    /// (профіль Production), false — від каталогу застосунку (AppContext.BaseDirectory).
    /// </summary>
    public bool UseLocalAppData { get; init; }

    /// <summary>
    /// Повний шлях до файлу даних. Каталог створюється, якщо його ще немає.
    /// Шлях збирається через Path.Combine — роздільник підставляє ОС.
    /// </summary>
    public string ResolveFullPath(string baseDir)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseDir);
        var root = Path.IsPathRooted(DataPath) ? DataPath : Path.Combine(baseDir, DataPath);
        Directory.CreateDirectory(root);
        return Path.GetFullPath(Path.Combine(root, FileName));
    }
}

public sealed class LoggingOptions
{
    public string MinimumLevel { get; init; } = nameof(LogLevel.Information);

    public LogLevel Level =>
        Enum.TryParse<LogLevel>(MinimumLevel, ignoreCase: true, out var level) ? level : LogLevel.Information;
}

/// <summary>Ключ варіанта «Бібліотека»: Library:LoanDays — типовий термін видачі.</summary>
public sealed class LibraryOptions
{
    public int LoanDays { get; init; } = 14;
}

public enum LogLevel
{
    Trace,
    Debug,
    Information,
    Warning,
    Error,
    None
}
