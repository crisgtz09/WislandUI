using System.Runtime.InteropServices;

namespace WislandUI.Adapters.Desktop;

internal static class PaintDiagnostics
{
    internal static bool IsRecoverable(Exception error) =>
        error is ArgumentException or ExternalException or ObjectDisposedException;

    internal static void Record(string surface, Exception error)
    {
        try
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WislandUI");
            Directory.CreateDirectory(folder);
            File.AppendAllText(Path.Combine(folder, "render.log"), $"[{DateTimeOffset.Now:O}] {surface}: {error}{Environment.NewLine}");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
