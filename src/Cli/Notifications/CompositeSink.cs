using Core.Abstractions;
using Core.Events;

namespace Cli.Notifications;

/// <summary>
/// Сервіс приймає один INotificationSink; композит дозволяє передати кілька (консоль + файл).
/// </summary>
public sealed class CompositeSink(params INotificationSink[] sinks) : INotificationSink
{
    public void Notify(LibraryChangedEventArgs change)
    {
        foreach (var sink in sinks)
            sink.Notify(change);
    }
}
