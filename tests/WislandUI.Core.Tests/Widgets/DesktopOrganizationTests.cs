using WislandUI.Application.Ports.Outbound;
using WislandUI.Application.UseCases;
using WislandUI.Domain.Desktop;

namespace WislandUI.Core.Tests.Widgets;

public sealed class DesktopOrganizationTests
{
    [Theory]
    [InlineData(".PDF", false, DesktopItemKind.Document)]
    [InlineData(".lnk", false, DesktopItemKind.Application)]
    [InlineData(".zip", true, DesktopItemKind.Folder)]
    [InlineData(".webp", false, DesktopItemKind.Media)]
    public void ClassifiesWithoutChangingPath(string extension, bool directory, DesktopItemKind expected) =>
        Assert.Equal(expected, DesktopItem.Classify(extension, directory));

    [Fact]
    public void GroupsAndDeduplicatesWithoutChangingSourceItems()
    {
        DesktopItem[] source =
        [
            new("Z.pdf", @"C:\Desktop\Z.pdf", DesktopItemKind.Document),
            new("Folder", @"C:\Desktop\Folder", DesktopItemKind.Folder),
            new("A.pdf", @"C:\Public\A.pdf", DesktopItemKind.Document),
            new("Z.pdf", @"c:\desktop\z.pdf", DesktopItemKind.Document)
        ];
        var result = new DesktopOrganizationService(new Reader(source)).List();
        Assert.Equal(new[] { source[1], source[2], source[0] }, result.ToArray());
        Assert.Equal(4, source.Length);
    }

    private sealed class Reader(IReadOnlyList<DesktopItem> items) : IDesktopItemReader
    {
        public IReadOnlyList<DesktopItem> Read() => items;
    }
}
