using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace PropertyManagement.Models;
    public class UserAdmin : User{
        // Administra a los demás administradores y puede eliminar clientes y propiedades
        public bool IsSuperAdmin { get; set; }

        // Sin acceso no puede iniciar sesión, pero se conserva su registro
        public bool IsActive { get; set; } = true;
    }
