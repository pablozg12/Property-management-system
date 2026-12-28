using PropertyManagement.Models;
using PropertyManagement.Services;

namespace PropertyManagement.Tests;

public sealed class UserServiceTests : IDisposable
{
    private readonly TestDatabase _db = new();

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task HashesPasswordsAndAuthenticates()
    {
        using var context = _db.CreateContext();
        var service = new UserService(context);
        var admin = await service.RegisterAdminAsync(new UserAdmin { Name = "A", LastNamePaternal = "B", Email = "a@x.y", Password = "clave-segura" });

        Assert.NotEqual("clave-segura", admin.Password);
        Assert.NotNull(await service.AuthenticateAsync("a@x.y", "clave-segura"));
        Assert.Null(await service.AuthenticateAsync("a@x.y", "otra"));
        Assert.Null(await service.AuthenticateAsync("nadie@x.y", "clave-segura"));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RegisterClientAsync(new UserClient { Name = "A", LastNamePaternal = "B", Email = "a@x.y", Password = "clave-segura", IdFrontFile = "f", IdBackFile = "b" }));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RegisterClientAsync(new UserClient { Name = "A", LastNamePaternal = "B", Email = "nuevo@x.y", Password = "clave-segura", IdFrontFile = "f" }));
    }

    [Fact]
    public async Task HashesOldPlainPasswordsOnce()
    {
        _db.AddClient("viejo@x.y"); // se guarda con la contraseña "x" en texto plano
        using var context = _db.CreateContext();
        var service = new UserService(context);

        Assert.Equal(1, await service.HashPlainPasswordsAsync());
        Assert.Equal(0, await service.HashPlainPasswordsAsync());
        Assert.NotNull(await service.AuthenticateAsync("viejo@x.y", "x"));
    }
}
