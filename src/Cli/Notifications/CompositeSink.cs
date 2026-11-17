using Core.Abstractions;
using Core.Events;

namespace Cli.Notifications;

public sealed class CompositeSink(params INotificationSink[] sinks) : INotificationSink
{
    public void Notify(LibraryChangedEventArgs change)
    {
        foreach (var sink in sinks)
            sink.Notify(change);
    }
}
