using Pero.Domain.Common;

namespace Pero.UnitTests.Common;

/// <summary>
/// Папката със снимките е публична, а тази с документите не е (Р182). Ако
/// едната е в другата, разделянето е само на думи.
/// </summary>
public class FolderOverlapTests
{
    [Theory]
    [InlineData(@"D:\pero\storage\media", @"D:\pero\storage\media")]
    // Едната в другата; тестът ги обръща и пита в двете посоки.
    [InlineData(@"D:\pero\storage", @"D:\pero\storage\orders")]
    [InlineData(@"D:\pero\storage\media", @"D:\pero\storage\media\a\b\orders")]
    [InlineData(@"D:\", @"D:\pero\storage\orders")]
    [InlineData("/", "/srv/pero/orders")]
    // Windows не различава главни и малки букви в имената на папки.
    [InlineData(@"D:\Pero\Storage\MEDIA", @"d:\pero\storage\media")]
    [InlineData(@"D:\Pero\STORAGE", @"d:\pero\storage\orders")]
    // Крайната черта и видът ѝ не са от значение.
    [InlineData(@"D:\pero\storage\media\", @"D:\pero\storage\media")]
    [InlineData(@"D:\pero\storage\media/", @"D:\pero\storage\media\")]
    [InlineData("/srv/pero/media/", "/srv/pero/media")]
    [InlineData("D:/pero/storage/media", @"D:\pero\storage\media\orders")]
    public void Zastapvat_se(string parva, string vtora)
    {
        Assert.True(FolderOverlap.Exists(parva, vtora));
        Assert.True(FolderOverlap.Exists(vtora, parva));
    }

    [Theory]
    [InlineData(@"D:\pero\storage\media", @"D:\pero\storage\orders")]
    // Общо начало на името не е обща папка.
    [InlineData(@"D:\pero\storage\media", @"D:\pero\storage\media-2")]
    [InlineData(@"D:\pero\storage\media\", @"D:\pero\storage\media-2\")]
    [InlineData("/srv/pero/media", "/srv/pero/media-2")]
    [InlineData(@"D:\storage", @"E:\storage")]
    public void Ne_se_zastapvat(string parva, string vtora)
    {
        Assert.False(FolderOverlap.Exists(parva, vtora));
        Assert.False(FolderOverlap.Exists(vtora, parva));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Prazen_pat_hvarlya(string prazen)
    {
        // Празното не е „няма застъпване“, а липсваща настройка.
        Assert.Throws<ArgumentException>(() => FolderOverlap.Exists(prazen, @"D:\pero"));
        Assert.Throws<ArgumentException>(() => FolderOverlap.Exists(@"D:\pero", prazen));
    }
}
