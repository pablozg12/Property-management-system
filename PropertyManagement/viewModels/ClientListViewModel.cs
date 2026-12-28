using System.Globalization;

namespace PropertyManagement.ViewModels;

public class ClientListViewModel
{
    public List<ClientRowViewModel> Clients { get; set; } = new();
    public string? Search { get; set; }
    public EditClientViewModel Form { get; set; } = new();

    // Reabre la ventana cuando el formulario tiene errores
    public bool ShowForm { get; set; }
}

public class ClientRowViewModel
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string LastNamePaternal { get; set; } = string.Empty;
    public string? LastNameMaternal { get; set; }
    public string FullName => $"{Name} {LastNamePaternal} {LastNameMaternal}".Trim();
    public string Email { get; set; } = string.Empty;
    public string? PhoneNum { get; set; }
    public decimal Debt { get; set; }
    public bool HasIdFront { get; set; }
    public bool HasIdBack { get; set; }

    // Propiedad de la renta activa; null si no tiene
    public string? RentedProperty { get; set; }

    // Puede iniciar una renta: está habilitado y no tiene otra activa
    public bool IsAvailable { get; set; }

    // Con rentas en el historial no se puede eliminar
    public bool HasHistory { get; set; }

    public string DebtText
    {
        get
        {
            var amount = Math.Abs(Debt);
            var text = "$" + amount.ToString(amount % 1 == 0 ? "0" : "0.00", CultureInfo.InvariantCulture);
            return Debt < 0 ? $"{text} a favor" : text;
        }
    }
}
