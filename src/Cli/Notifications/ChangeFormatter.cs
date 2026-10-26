using Core.Events;

namespace Cli.Notifications;

/// <summary>
/// Один формат рядка журналу для обробника події і для приймачів INotificationSink.
/// </summary>
public static class ChangeFormatter
{
    public static string Format(LibraryChangedEventArgs e) =>
        $"{e.At:HH:mm:ss} {e.Kind,-12} {e.CopyId,-8} {e.Delta,3:+0;-0} {Describe(e)} → доступно {e.AvailableAfter} (ISBN {e.Isbn})";

    private static string Describe(LibraryChangedEventArgs e) => e.Kind switch
    {
        LibraryChangeKind.BookAdded => "додано до фонду",
        LibraryChangeKind.CopyIssued => $"видано читачу {e.ReaderId} до {e.DueDate:yyyy-MM-dd}",
        LibraryChangeKind.CopyReturned => "повернено до бібліотеки",
        LibraryChangeKind.CopyRemoved => "списано з фонду",
        _ => e.Kind.ToString()
    };
}
