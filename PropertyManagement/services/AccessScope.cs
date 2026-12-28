namespace PropertyManagement.Services;

using System.Security.Claims;
using PropertyManagement.Models;

// Quién hace la petición actual. ApplicationDBContext lo usa para filtrar todas las consultas
public class AccessScope{
    private readonly IHttpContextAccessor _accessor;

    public AccessScope(IHttpContextAccessor accessor){
        _accessor = accessor;
    }

    // El superadmin y las tareas internas (arranque y actualización de deudas) ven todo
    public bool SeesAll => _accessor.HttpContext == null || _accessor.HttpContext.User.IsInRole(Roles.SuperAdmin);

    // Sin sesión es 0: no coincide con nadie, así que no se ve nada
    public long UserId => long.TryParse(_accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
}
