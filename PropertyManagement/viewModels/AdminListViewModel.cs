using PropertyManagement.Models;

namespace PropertyManagement.ViewModels;

public class AdminListViewModel
{
    public List<UserAdmin> Admins { get; set; } = new();

    // Quien está viendo la pantalla: no puede quitarse el acceso ni cambiar su tipo de cuenta
    public long CurrentUserId { get; set; }

    public EditAdminViewModel Form { get; set; } = new();

    // Reabre la ventana cuando el formulario tiene errores
    public bool ShowForm { get; set; }
}
