namespace PropertyManagement.Services;

// Guarda las fotos en una carpeta del servidor. En la base de datos solo queda la ruta
public class PhotoStorage{
    public const string UrlPrefix = "/uploads/";
    private const long MaxBytes = 5 * 1024 * 1024;

    private readonly string _folder;

    public PhotoStorage(string folder){
        _folder = folder;
        Directory.CreateDirectory(folder);
    }

    public async Task<string> SaveAsync(IFormFile photo){
        if (photo.Length > MaxBytes)
        {
            throw new InvalidOperationException("La foto no puede superar los 5 MB.");
        }

        await using var source = photo.OpenReadStream();
        var header = new byte[12];
        var read = await source.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false);
        var extension = read == header.Length ? DetectExtension(header) : null;
        if (extension == null)
        {
            throw new InvalidOperationException("La foto debe ser JPG, PNG o WebP.");
        }

        // Nombre propio: nunca se usa el que envía el navegador
        var name = Guid.NewGuid().ToString("N") + extension;
        source.Position = 0;
        await using var target = File.Create(Path.Combine(_folder, name));
        await source.CopyToAsync(target);
        return UrlPrefix + name;
    }

    public void Delete(string? path){
        if (path != null && path.StartsWith(UrlPrefix))
        {
            File.Delete(Path.Combine(_folder, Path.GetFileName(path)));
        }
    }

    // Se mira el contenido, porque la extensión del archivo se puede falsificar
    internal static string? DetectExtension(byte[] header)
    {
        if (header.AsSpan().StartsWith(new byte[] { 0xFF, 0xD8, 0xFF })) return ".jpg";
        if (header.AsSpan().StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return ".png";
        if (header.AsSpan(0, 4).SequenceEqual("RIFF"u8) && header.AsSpan(8, 4).SequenceEqual("WEBP"u8)) return ".webp";
        return null;
    }
}
