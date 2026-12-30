namespace PropertyManagement.ViewModels;

public class PropertyListViewModel
{
    public List<BuildingCardViewModel> Buildings { get; set; } = new();

    public List<PropertyCardViewModel> Cards { get; set; } = new();

    // Posibles dueños: solo los usa el superadmin
    public List<OwnerOption> Owners { get; set; } = new();

    public PropertyFormViewModel Form { get; set; } = new();

    // Reabre la ventana cuando el formulario tiene errores
    public bool ShowForm { get; set; }
}

public record OwnerOption(long Id, string Name);
