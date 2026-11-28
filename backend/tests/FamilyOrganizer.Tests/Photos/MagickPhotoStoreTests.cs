using FamilyOrganizer.Application.Common;
using FamilyOrganizer.Infrastructure;
using FamilyOrganizer.Infrastructure.Photos;
using ImageMagick;

namespace FamilyOrganizer.Tests.Photos;

public sealed class MagickPhotoStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "fo-photo-tests-" + Guid.NewGuid().ToString("N"));
    private readonly MagickPhotoStore _store;

    public MagickPhotoStoreTests() => _store = new MagickPhotoStore(new StorageOptions { DataPath = _dir });

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    private static MemoryStream MakeImage(uint width, uint height, MagickFormat format, Action<MagickImage>? configure = null)
    {
        using var image = new MagickImage(MagickColors.SkyBlue, width, height);
        configure?.Invoke(image);
        image.Format = format;
        var stream = new MemoryStream();
        image.Write(stream);
        stream.Position = 0;
        return stream;
    }

    [Fact]
    public async Task Large_jpeg_is_downscaled_and_thumbnailed()
    {
        await using var input = MakeImage(5000, 2500, MagickFormat.Jpeg);
        var stored = await _store.SaveAsync(input, "big.jpg", CancellationToken.None);

        Assert.Equal((3840, 1920), (stored.Width, stored.Height));
        Assert.Equal("image/jpeg", stored.ContentType);
        using var thumb = new MagickImage(_store.GetPath(stored.ThumbnailFileName)!);
        Assert.Equal(480u, thumb.Width);
        Assert.Equal(240u, thumb.Height);
    }

    [Fact]
    public async Task Orientation_is_applied_and_metadata_removed()
    {
        await using var input = MakeImage(400, 200, MagickFormat.Jpeg, img =>
        {
            var exif = new ExifProfile();
            exif.SetValue(ExifTag.Orientation, (ushort)6); // rotate 90° clockwise when displayed
            exif.SetValue(ExifTag.DateTimeOriginal, "2024:07:04 18:30:05");
            exif.SetValue(ExifTag.GPSLatitudeRef, "N");
            img.SetProfile(exif);
            img.Orientation = Orientation.RightTop;
        });

        var stored = await _store.SaveAsync(input, "rotated.jpg", CancellationToken.None);

        Assert.Equal((200, 400), (stored.Width, stored.Height));
        Assert.Equal(new DateTime(2024, 7, 4, 18, 30, 5), stored.TakenAt);
        using var saved = new MagickImage(_store.GetPath(stored.FileName)!);
        Assert.Null(saved.GetExifProfile());
    }

    [Fact]
    public async Task Png_stays_png()
    {
        await using var input = MakeImage(300, 300, MagickFormat.Png);
        var stored = await _store.SaveAsync(input, "drawing.png", CancellationToken.None);
        Assert.Equal("image/png", stored.ContentType);
        Assert.EndsWith(".png", stored.FileName);
    }

    [Fact]
    public async Task Garbage_is_rejected()
    {
        await using var input = new MemoryStream("definitely not an image"u8.ToArray());
        await Assert.ThrowsAsync<ValidationException>(() => _store.SaveAsync(input, "fake.jpg", CancellationToken.None));
    }

    [Fact]
    public async Task Delete_removes_files_and_ignores_path_traversal()
    {
        await using var input = MakeImage(100, 100, MagickFormat.Jpeg);
        var stored = await _store.SaveAsync(input, "a.jpg", CancellationToken.None);

        Assert.Null(_store.GetPath("../" + stored.FileName));
        _store.Delete(stored.FileName, stored.ThumbnailFileName);
        Assert.Null(_store.GetPath(stored.FileName));
        Assert.Null(_store.GetPath(stored.ThumbnailFileName));
    }
}
