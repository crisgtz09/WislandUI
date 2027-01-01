using WislandUI.Application.Ports.Outbound;
using WislandUI.Domain.Desktop;

namespace WislandUI.Adapters.Windows.Desktop;

public sealed class WindowsDesktopItemReader : IDesktopItemReader
{
    public IReadOnlyList<DesktopItem> Read()
    {
        var items = new List<DesktopItem>();
        foreach (var folder in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory })
        {
            string root = Environment.GetFolderPath(folder);
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;
            try
            {
                foreach (string path in Directory.EnumerateFileSystemEntries(root))
                {
                    try
                    {
                        var attributes = File.GetAttributes(path);
                        if ((attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                        var kind = DesktopItem.Classify(Path.GetExtension(path), (attributes & FileAttributes.Directory) != 0);
                        items.Add(new DesktopItem(Path.GetFileName(path), path, kind));
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return items;
    }
}
