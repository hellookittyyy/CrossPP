namespace Core.Events;

/// <summary>
/// Дані події: що сталося з примірником і який стан після зміни.
/// ReaderId та DueDate заповнені лише для CopyIssued.
/// </summary>
public sealed class LibraryChangedEventArgs(
    string copyId, string isbn, LibraryChangeKind kind, int delta, int availableAfter,
    string? readerId = null, DateOnly? dueDate = null) : EventArgs
{
    public string CopyId { get; } = copyId;
    public string Isbn { get; } = isbn;
    public LibraryChangeKind Kind { get; } = kind;
    public int Delta { get; } = delta;                    // на скільки змінилась кількість доступних примірників ISBN
    public int AvailableAfter { get; } = availableAfter;  // доступно примірників цього ISBN після зміни
    public string? ReaderId { get; } = readerId;
    public DateOnly? DueDate { get; } = dueDate;
    public DateTimeOffset At { get; } = DateTimeOffset.Now;
}
