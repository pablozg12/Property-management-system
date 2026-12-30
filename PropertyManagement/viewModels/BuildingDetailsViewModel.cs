using PropertyManagement.Models;

namespace PropertyManagement.ViewModels;

public class BuildingDetailsViewModel
{
    public string Name { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public string? Zone { get; set; }
    public string? Address { get; set; }
    public string? Description { get; set; }
    public List<ApartmentRowViewModel> Apartments { get; set; } = new();
}

public class ApartmentRowViewModel
{
    public string Name { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public string? Zone { get; set; }
    public decimal MonthlyPayment { get; set; }
    public string Status { get; set; } = string.Empty;
}