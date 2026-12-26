namespace PropertyManagement.ViewModels;

public class PropertyListViewModel
{
    public List<PropertyCardViewModel> Cards { get; set; } = new();
    public PropertyFormViewModel Form { get; set; } = new();

    // Reabre la ventana cuando el formulario tiene errores
    public bool ShowForm { get; set; }
}
