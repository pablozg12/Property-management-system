namespace PropertyManagement.Services;

using System.ComponentModel.DataAnnotations;
using PropertyManagement.Models;

// Tareas de arranque: proteger contraseñas antiguas y crear el primer administrador
public static class AccountInitializer{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var userService = scope.ServiceProvider.GetRequiredService<UserService>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("AccountInitializer");

        var hashed = await userService.HashPlainPasswordsAsync();
        if (hashed > 0)
        {
            logger.LogInformation("Se convirtieron a hash {Count} contraseñas en texto plano.", hashed);
        }

        if (await userService.AnyAdminAsync())
        {
            return;
        }

        var email = Environment.GetEnvironmentVariable("ADMIN_EMAIL");
        var password = Environment.GetEnvironmentVariable("ADMIN_PASSWORD");
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("No hay administradores. Define ADMIN_EMAIL y ADMIN_PASSWORD en .env para crear el primero.");
            return;
        }

        if (!new EmailAddressAttribute().IsValid(email) || password.Length < 8)
        {
            throw new InvalidOperationException("ADMIN_EMAIL debe ser un correo válido y ADMIN_PASSWORD tener al menos 8 caracteres.");
        }

        await userService.RegisterAdminAsync(new UserAdmin
        {
            Name = "Administrador",
            LastNamePaternal = "Principal",
            Email = email,
            Password = password,
            IsSuperAdmin = true
        });
        logger.LogInformation("Se creó el primer administrador, con permisos de superadmin.");
    }
}
