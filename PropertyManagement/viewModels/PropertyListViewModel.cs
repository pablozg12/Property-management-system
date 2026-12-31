namespace PropertyManagement.ViewModels;

public class PropertyListViewModel
{
    // Edificios, casas y locales. Los departamentos se ven dentro de su edificio
    public List<PropertyCardViewModel> Cards { get; set; } = new();
}

public record OwnerOption(long Id, string Name);
