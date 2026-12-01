namespace Core;

/// <summary>
/// Технічна помилка сховища або формату файлу (наприклад, синтаксично зіпсований JSON).
/// Початковий виняток (JsonException) зберігається в InnerException — у ньому рядок
/// і позиція помилки, без яких діагностика неможлива.
/// </summary>
public sealed class StorageException : Exception
{
    public StorageException(string message, Exception inner) : base(message, inner) { }
}
