using System;
using System.IO;
using System.Text;

namespace AudioMirror.App.Services;

/// <summary>
/// Very small file logger to capture runtime errors to disk.
/// </summary>
public static class Log
{
    private static readonly object _sync = new();
    private static readonly string _logFilePath;

    static Log()
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AudioMirror", "logs");
        _logFilePath = Path.Combine(folder, "AudioMirror.log");
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch
        {
            // Swallow directory errors to avoid breaking the app when logging fails.
        }
    }

    public static string LogFilePath => _logFilePath;

    public static void Info(string message) => Write("INFO", message);

    public static void Error(string message, Exception? ex = null)
    {
        var builder = new StringBuilder(message);
        if (ex != null)
        {
            builder.Append(" | ").Append(ex);
        }
        Write("ERROR", builder.ToString());
    }

    private static void Write(string level, string message)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] [T{Environment.CurrentManagedThreadId}] {message}";
        lock (_sync)
        {
            try
            {
                File.AppendAllText(_logFilePath, line + Environment.NewLine);
            }
            catch
            {
                // Never throw from logging.
            }
        }
    }
}
