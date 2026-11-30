using System.IO;
using System.Text;

namespace ZsaOs.Shell.Infrastructure;

public static class ZsaLogger
{
    private const long MaxLogBytes = 2L * 1024L * 1024L;
    private const int KeepTailBytes = 512 * 1024;
    private static readonly object Sync = new();

    public static string LogsDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ZSA_OS",
        "logs");

    public static string LogFilePath => Path.Combine(LogsDirectory, "zsa_os.log");

    public static void LogInfo(string area, string message) => WriteEntry("INFO", area, message, null);

    public static void LogWarn(string area, string message, Exception? ex = null) => WriteEntry("WARN", area, message, ex);

    public static void LogError(string area, string message, Exception? ex = null) => WriteEntry("ERROR", area, message, ex);

    private static void WriteEntry(string level, string area, string message, Exception? ex)
    {
        try
        {
            lock (Sync)
            {
                Directory.CreateDirectory(LogsDirectory);
                TruncateIfOversizedLocked();

                var sb = new StringBuilder(256);
                sb.Append('[').Append(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")).Append("] ");
                sb.Append('[').Append(level).Append("] ");
                sb.Append('[').Append(string.IsNullOrWhiteSpace(area) ? "Shell" : area).Append("] ");
                sb.AppendLine(message);

                if (ex is not null)
                {
                    sb.AppendLine(ex.ToString());
                }

                File.AppendAllText(LogFilePath, sb.ToString(), Encoding.UTF8);
            }
        }
        catch
        {
            // Logging must never crash the shell
        }
    }

    private static void TruncateIfOversizedLocked()
    {
        try
        {
            var info = new FileInfo(LogFilePath);
            if (!info.Exists || info.Length <= MaxLogBytes)
            {
                return;
            }

            byte[] tail;
            using (var fs = new FileStream(LogFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                int bytesToRead = (int)Math.Min(KeepTailBytes, fs.Length);
                fs.Seek(-bytesToRead, SeekOrigin.End);
                tail = new byte[bytesToRead];
                int read = fs.Read(tail, 0, bytesToRead);
                if (read < bytesToRead)
                {
                    Array.Resize(ref tail, read);
                }
            }

            var header = Encoding.UTF8.GetBytes(
                $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff}] [INFO] [ZsaLogger] Log automatycznie przycięty (przekroczono 2 MB).\r\n");

            using var outFs = new FileStream(LogFilePath, FileMode.Create, FileAccess.Write, FileShare.Read);
            outFs.Write(header, 0, header.Length);
            outFs.Write(tail, 0, tail.Length);
        }
        catch
        {
            // Ignore truncation errors
        }
    }
}
