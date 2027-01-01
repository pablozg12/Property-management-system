using PropertyManagement.Models;

namespace PropertyManagement.ViewModels;

public class BuildingDetailsViewModel
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public string? Zone { get; set; }
    public string? Address { get; set; }
    public string? Description { get; set; }
    public List<ApartmentRowViewModel> Apartments { get; set; } = new();
}

public class ApartmentRowViewModel
{
    public long Id { get; set; }
    public bool IsAvailable { get; set; }
    public bool HasActiveRent { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal MonthlyPayment { get; set; }
    public decimal? DailyPayment { get; set; }
    public string Status { get; set; } = string.Empty;
}