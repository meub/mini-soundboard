using System.IO;

namespace MiniSoundboard.Services;

public static class LogService
{
    private static readonly string LogDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "MiniSoundboard", "logs");

    private static readonly string LogPath = Path.Combine(LogDir, "app.log");

    public static void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(LogDir);
            var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}";
            File.AppendAllText(LogPath, line);
        }
        catch
        {
            // Logging should never crash the app
        }
    }

    public static void LogError(string message, Exception? ex = null)
    {
        var text = ex != null ? $"ERROR: {message} - {ex.Message}" : $"ERROR: {message}";
        Log(text);
    }
}
