using Core.Configuration;

namespace Cli.Logging;

/// <summary>
/// Мінімальний журнал у stderr з рівнем із конфігурації (Logging:MinimumLevel):
/// Development → Debug (детально), Production → Warning (лише проблеми).
/// stdout лишається для результатів команд.
/// </summary>
public sealed class ConsoleLog(LogLevel minimum)
{
    public LogLevel Minimum { get; } = minimum;

    public bool IsEnabled(LogLevel level) =>
        Minimum != LogLevel.None && level != LogLevel.None && level >= Minimum;

    public void Trace(string message) => Write(LogLevel.Trace, message);
    public void Debug(string message) => Write(LogLevel.Debug, message);
    public void Info(string message) => Write(LogLevel.Information, message);
    public void Warn(string message) => Write(LogLevel.Warning, message);
    public void Error(string message) => Write(LogLevel.Error, message);

    private void Write(LogLevel level, string message)
    {
        if (!IsEnabled(level)) return;
        string tag = level switch
        {
            LogLevel.Trace => "trce",
            LogLevel.Debug => "dbug",
            LogLevel.Information => "info",
            LogLevel.Warning => "warn",
            _ => "fail"
        };
        Console.Error.WriteLine($"{tag}: {message}");
    }
}
