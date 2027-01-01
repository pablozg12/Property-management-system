using PropertyManagement.Models;

namespace PropertyManagement.ViewModels;

public class CatalogItemViewModel
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public PropertyType Type { get; set; }
    public decimal MonthlyPayment { get; set; }
    public decimal? DailyPayment { get; set; }
    public string? Description { get; set; }
    public List<string> Photos { get; set; } = new();
    public decimal FirstPayment => MonthlyPayment * 2;
    public string? Zone { get; set; }
    public string? Address { get; set; }
}