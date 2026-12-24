namespace PropertyManagement.ViewModels;

public class UserListItemViewModel
{
    public long Id { get; set; }    
    public string? Name { get; set; }
    public string? LastNamePaternal { get; set; }
    public string? LastNameMaternal { get; set; }
    public string? Email { get; set; }
    public string? PhoneNum { get; set; }
    public string? Role { get; set; }
}