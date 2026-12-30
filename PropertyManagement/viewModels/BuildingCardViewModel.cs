using PropertyManagement.Models;

namespace PropertyManagement.ViewModels;

public class BuildingCardViewModel
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public string? Zone { get; set; }
    public string? Photo { get; set; }
    public int Available { get; set; }
    public int Total { get; set; }
}