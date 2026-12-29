namespace PropertyManagement.Services;

using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

// Guarda la INE de los clientes cifrada y fuera de las carpetas públicas: solo se puede leer con ReadAsync.
// Las claves las administra ASP.NET y no están en el proyecto; sin ellas los archivos no se pueden recuperar
public class IdDocumentStorage{
    private const int MaxMegabytes = 10;

    private readonly string _folder;
    private readonly IDataProtector _protector;

    public IdDocumentStorage(string folder, IDataProtectionProvider protection){
        _folder = folder;
        _protector = protection.CreateProtector("ClientIdDocuments");
        Directory.CreateDirectory(folder);
    }

    // Devuelve el nombre con el que se guardó
    public async Task<string> SaveAsync(IFormFile photo){
        if (photo.Length > MaxMegabytes * 1024 * 1024)
        {
            throw new InvalidOperationException($"Cada foto de la INE puede pesar hasta {MaxMegabytes} MB.");
        }

        using var content = new MemoryStream();
        await photo.CopyToAsync(content);
        var bytes = content.ToArray();
        if (ContentTypeOf(bytes) == null)
        {
            throw new InvalidOperationException("Las fotos de la INE deben ser JPG, PNG o WebP.");
        }

        var name = Guid.NewGuid().ToString("N") + ".bin";
        await File.WriteAllBytesAsync(Path.Combine(_folder, name), _protector.Protect(bytes));
        return name;
    }

    // Devuelve null si el archivo no existe o no se puede descifrar
    public async Task<(byte[] Content, string ContentType)?> ReadAsync(string name){
        try
        {
            var bytes = _protector.Unprotect(await File.ReadAllBytesAsync(PathOf(name)));
            return ContentTypeOf(bytes) is string type ? (bytes, type) : null;
        }
        catch (Exception ex) when (ex is FileNotFoundException or CryptographicException)
        {
            return null;
        }
    }

    public void Delete(string? name){
        if (name != null)
        {
            File.Delete(PathOf(name));
        }
    }

    private string PathOf(string name) => Path.Combine(_folder, Path.GetFileName(name));

    private static string? ContentTypeOf(byte[] bytes) => bytes.Length < 12 ? null : PhotoStorage.DetectExtension(bytes[..12]) switch
    {
        ".jpg" => "image/jpeg",
        ".png" => "image/png",
        ".webp" => "image/webp",
        _ => null
    };

    // Guarda las fotos elegidas y ejecuta la operación. Si algo falla, no deja archivos sueltos
    public async Task<T> SaveWithAsync<T>(IFormFile? front, IFormFile? back, Func<string?, string?, Task<T>> action){
        string? frontName = null, backName = null;
        try
        {
            frontName = front == null ? null : await SaveAsync(front);
            backName = back == null ? null : await SaveAsync(back);
            return await action(frontName, backName);
        }
        catch
        {
            Delete(frontName);
            Delete(backName);
            throw;
        }
    }
}
