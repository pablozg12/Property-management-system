namespace PropertyManagement.ViewModels;

public class PropertyCardViewModel
{
    // Id del edificio si IsBuilding, o de la propiedad si no
    public long Id { get; set; }
    public bool IsBuilding { get; set; }
    public string OwnerName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<string> Photos { get; set; } = new();

    // Casas y locales
    public bool IsAvailable { get; set; }
    public bool HasActiveRent { get; set; }

    // Edificios: departamentos en total y disponibles
    public int Total { get; set; }
    public int Available { get; set; }
}
