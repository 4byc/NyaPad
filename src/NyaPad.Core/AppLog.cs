namespace NyaPad.Core;

/// <summary>A log file that never grows past about twice its limit: the file itself and one old copy.</summary>
public sealed class AppLog(string file, long maxBytes = 1024 * 1024)
{
    readonly Lock gate = new();

    public void Write(string text)
    {
        lock (gate)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                if (File.Exists(file) && new FileInfo(file).Length >= maxBytes)
                    File.Move(file, Path.ChangeExtension(file, ".old.log"), overwrite: true);
                File.AppendAllText(file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {text}{Environment.NewLine}");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // The log must never be the reason something stops working.
            }
        }
    }
}
