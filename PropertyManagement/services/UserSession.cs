namespace PropertyManagement.Services;

using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using PropertyManagement.Data;
using PropertyManagement.Models;

// Datos de la sesión y su comprobación en cada petición
public static class UserSession{
    private const string StampClaim = "stamp";

    public static ClaimsPrincipal CreatePrincipal(User user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.IdUser.ToString()),
            new(ClaimTypes.Name, user.Name),
            new(ClaimTypes.Role, user is UserAdmin ? Roles.Admin : Roles.Client),
            new(StampClaim, StampOf(user))
        };
        if (user is UserAdmin { IsSuperAdmin: true })
        {
            claims.Add(new(ClaimTypes.Role, Roles.SuperAdmin));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
    }

    // Cierra la sesión si la cuenta se eliminó o se desactivó, o si cambiaron sus permisos o su contraseña
    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        // Los estilos, las imágenes y las páginas públicas no necesitan la consulta
        if (context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() != null)
        {
            return;
        }

        var database = context.HttpContext.RequestServices.GetRequiredService<ApplicationDBContext>();
        var id = long.Parse(context.Principal!.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await database.Users.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(u => u.IdUser == id, context.HttpContext.RequestAborted);

        if (user == null || context.Principal!.FindFirstValue(StampClaim) != StampOf(user))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync();
        }
    }

    // Cambia cuando cambian los permisos, el acceso o la contraseña
    private static string StampOf(User user)
    {
        var access = user is UserAdmin admin ? $"admin:{admin.IsSuperAdmin}:{admin.IsActive}" : "client";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{access}:{user.Password}")));
    }
}
