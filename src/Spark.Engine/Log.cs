using System;

namespace Spark.Engine;

public enum LogLevel
{
    Info = 0,
    Warning = 1,
    Error = 2
}

/// <summary>One log line, optionally tied to the object that produced it.</summary>
public readonly record struct LogEntry(LogLevel Level, string Message, GameObject? Source, int Frame);

/// <summary>
/// Logging. Goes to the console and to the editor's console panel via <see cref="EntryLogged"/>.
/// Kept tiny on purpose; a real logging pipeline is not what makes an engine easy to use.
/// </summary>
public static class Log
{
    /// <summary>Set false to silence console output (tests do this).</summary>
    public static bool WriteToConsole { get; set; } = true;

    public static event Action<LogEntry>? EntryLogged;

    public static int ErrorCount { get; private set; }

    public static int WarningCount { get; private set; }

    public static void Info(string message, GameObject? source = null) => Emit(LogLevel.Info, message, source);

    public static void Warn(string message, GameObject? source = null) => Emit(LogLevel.Warning, message, source);

    public static void Error(string message, GameObject? source = null) => Emit(LogLevel.Error, message, source);

    private static void Emit(LogLevel level, string message, GameObject? source)
    {
        if (level == LogLevel.Error) ErrorCount++;
        else if (level == LogLevel.Warning) WarningCount++;

        var entry = new LogEntry(level, message, source, Time.FrameCount);
        EntryLogged?.Invoke(entry);

        if (!WriteToConsole) return;

        string prefix = level switch
        {
            LogLevel.Warning => "[warn ]",
            LogLevel.Error => "[error]",
            _ => "[info ]"
        };

        string origin = source is null ? string.Empty : $" ({source.Name})";
        Console.WriteLine($"{prefix} {message}{origin}");
    }

    public static void Reset()
    {
        ErrorCount = 0;
        WarningCount = 0;
    }
}
