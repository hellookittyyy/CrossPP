namespace Core.Events;
public sealed class LibraryChangedEventArgs(
    string copyId, string isbn, LibraryChangeKind kind, int delta, int availableAfter,
    string? readerId = null, DateOnly? dueDate = null) : EventArgs
{
    public string CopyId { get; } = copyId;
    public string Isbn { get; } = isbn;
    public LibraryChangeKind Kind { get; } = kind;
    public int Delta { get; } = delta;
    public int AvailableAfter { get; } = availableAfter;
    public string? ReaderId { get; } = readerId;
    public DateOnly? DueDate { get; } = dueDate;
    public DateTimeOffset At { get; } = DateTimeOffset.Now;
}
