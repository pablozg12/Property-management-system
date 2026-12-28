using PropertyManagement.Models;

namespace PropertyManagement.ViewModels;

public class PropertyCardViewModel
{
    public long Id { get; set; }
    public long IdOwner { get; set; }
    public string OwnerName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public PropertyType Type { get; set; }
    public decimal MonthlyPayment { get; set; }
    public string? Description { get; set; }
    public List<string> Photos { get; set; } = new();
    public bool IsAvailable { get; set; }
    public bool HasActiveRent { get; set; }

    // Con rentas en el historial no se puede eliminar
    public bool HasHistory { get; set; }
}