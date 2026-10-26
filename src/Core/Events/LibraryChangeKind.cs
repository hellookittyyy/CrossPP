namespace Core.Events;

/// <summary>
/// Вид зміни стану бібліотеки, про яку LendingService сповіщає підписників.
/// </summary>
public enum LibraryChangeKind
{
    BookAdded,
    CopyIssued,
    CopyReturned,
    CopyRemoved
}
