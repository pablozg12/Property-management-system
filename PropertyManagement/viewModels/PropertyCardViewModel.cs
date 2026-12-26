namespace PropertyManagement.ViewModels;

public class PropertyCardViewModel
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Photo { get; set; }
    public bool IsAvailable { get; set; }
    public bool HasActiveRent { get; set; }
}