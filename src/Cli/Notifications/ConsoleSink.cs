using Core.Abstractions;
using Core.Events;

namespace Cli.Notifications;

public sealed class ConsoleSink(string prefix = "") : INotificationSink
{
    public void Notify(LibraryChangedEventArgs change) =>
        Console.WriteLine(prefix + ChangeFormatter.Format(change));
}
