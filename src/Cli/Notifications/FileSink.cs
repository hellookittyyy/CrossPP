using Core.Abstractions;
using Core.Events;

namespace Cli.Notifications;

public sealed class FileSink : INotificationSink
{
    private readonly string _path;

    public FileSink(string path)
    {
        _path = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
    }

    public string FilePath => _path;

    public void Notify(LibraryChangedEventArgs change) =>
        File.AppendAllText(_path, ChangeFormatter.Format(change) + Environment.NewLine);
}
