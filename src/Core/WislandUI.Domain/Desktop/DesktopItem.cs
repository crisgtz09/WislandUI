namespace WislandUI.Domain.Desktop;

public enum DesktopItemKind { Folder, Application, Document, Media, Archive, Other }

public sealed record DesktopItem(string Name, string Path, DesktopItemKind Kind)
{
    public static DesktopItemKind Classify(string extension, bool directory) =>
        directory ? DesktopItemKind.Folder : extension.ToLowerInvariant() switch
        {
            ".lnk" or ".url" or ".exe" or ".appref-ms" => DesktopItemKind.Application,
            ".pdf" or ".doc" or ".docx" or ".txt" or ".md" or ".xlsx" or ".xls" or ".pptx" or ".csv" => DesktopItemKind.Document,
            ".png" or ".jpg" or ".jpeg" or ".webp" or ".gif" or ".mp4" or ".mp3" or ".wav" or ".mkv" => DesktopItemKind.Media,
            ".zip" or ".rar" or ".7z" or ".tar" or ".gz" => DesktopItemKind.Archive,
            _ => DesktopItemKind.Other
        };
}
