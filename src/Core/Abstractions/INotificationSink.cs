using Core.Events;

namespace Core.Abstractions;

/// <summary>
/// Приймач сповіщень (додаткове завдання 1 лабораторної 6) — альтернатива події:
/// реалізацію передають у LendingService через конструктор, як і IBookStore.
/// </summary>
public interface INotificationSink
{
    void Notify(LibraryChangedEventArgs change);
}
