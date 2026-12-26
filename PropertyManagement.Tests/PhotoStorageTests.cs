using Microsoft.AspNetCore.Http;
using PropertyManagement.Services;

namespace PropertyManagement.Tests;

public sealed class PhotoStorageTests : IDisposable
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly PhotoStorage _storage;

    public PhotoStorageTests() => _storage = new PhotoStorage(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static FormFile Upload(byte[] content, string name) => new(new MemoryStream(content), 0, content.Length, "Photo", name);

    [Fact]
    public async Task SavesWithItsOwnNameAndDeletes()
    {
        var path = await _storage.SaveAsync(Upload(Png, "../../peligro.html"));

        var file = Assert.Single(Directory.GetFiles(_folder));
        Assert.Equal(PhotoStorage.UrlPrefix + Path.GetFileName(file), path);
        Assert.EndsWith(".png", file);
        Assert.Equal(Png, File.ReadAllBytes(file));

        _storage.Delete(path);
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact]
    public async Task RejectsFilesThatAreNotPhotosOrAreTooBig()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => _storage.SaveAsync(Upload("<script>alert(1)</script>"u8.ToArray(), "foto.png")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _storage.SaveAsync(Upload([.. Png, .. new byte[5 * 1024 * 1024]], "foto.png")));
        Assert.Empty(Directory.GetFiles(_folder));
    }
}
