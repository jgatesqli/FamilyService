using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Application.Photos;

namespace FamilyOrganizer.Tests.Photos;

public class PhotoRulesTests
{
    [Theory]
    [InlineData("beach.jpg", true)]
    [InlineData("IMG_0001.HEIC", true)]
    [InlineData("scan.PNG", true)]
    [InlineData("pic.webp", true)]
    [InlineData("pic.heif", true)]
    [InlineData("movie.mov", false)]
    [InlineData("doc.pdf", false)]
    [InlineData("noextension", false)]
    [InlineData("", false)]
    public void Allows_only_supported_extensions(string name, bool allowed) =>
        Assert.Equal(allowed, PhotoRules.IsAllowedExtension(name));

    [Theory]
    [InlineData(8000, 4000, 3840, 3840, 1920)]
    [InlineData(3000, 6000, 3840, 1920, 3840)]
    [InlineData(1024, 768, 3840, 1024, 768)] // never upscales
    [InlineData(4032, 3024, 480, 480, 360)]
    public void Fits_within_long_side(int w, int h, int max, int expectedW, int expectedH) =>
        Assert.Equal((expectedW, expectedH), PhotoRules.FitWithin(w, h, max));

    [Fact]
    public void Parses_exif_dates()
    {
        Assert.Equal(new DateTime(2024, 7, 4, 18, 30, 5), PhotoRules.ParseExifDate("2024:07:04 18:30:05"));
        Assert.Equal(new DateTime(2024, 7, 4, 18, 30, 5), PhotoRules.ParseExifDate("2024:07:04 18:30:05\0"));
        Assert.Null(PhotoRules.ParseExifDate("0000:00:00 00:00:00"));
        Assert.Null(PhotoRules.ParseExifDate("garbage"));
        Assert.Null(PhotoRules.ParseExifDate(null));
    }

    [Fact]
    public void Normalizes_captions()
    {
        Assert.Null(PhotoRules.NormalizeCaption("   "));
        Assert.Equal("Beach day", PhotoRules.NormalizeCaption("  Beach day "));
        Assert.Throws<ValidationException>(() => PhotoRules.NormalizeCaption(new string('x', 301)));
    }
}
