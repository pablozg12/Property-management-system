namespace PropertyManagement.ViewModels;

public class RentListViewModel
{
    public List<RentRowViewModel> Rents { get; set; } = new();

    // Rentas finalizadas con el depósito por liquidar
    public List<UnsettledRentViewModel> Unsettled { get; set; } = new();

    // Propiedades y clientes que pueden iniciar una renta
    public List<RentPropertyOption> Properties { get; set; } = new();
    public List<RentClientOption> Clients { get; set; } = new();

    public RentFormViewModel Form { get; set; } = new();

    // Reabre la ventana cuando el formulario tiene errores
    public bool ShowForm { get; set; }
}

public class RentRowViewModel
{
    public long Id { get; set; }
    public string PropertyName { get; set; } = string.Empty;
    public long IdOwner { get; set; }
    public string OwnerName { get; set; } = string.Empty;
    public long IdClient { get; set; }
    public string ClientName { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime FinishDate { get; set; }

    public int MinimumMonths { get; set; }

    // Se calcula con los pagos: no se puede cambiar desde la pantalla
    public bool IsPaid { get; set; }

    // Con pagos posteriores a la firma solo se puede cambiar la fecha de fin
    public bool HasLaterPayments { get; set; }

    // Si se cancela ahora, el cliente pierde el depósito
    public bool LosesDeposit { get; set; }
}

public record UnsettledRentViewModel(long Id, string PropertyName, string OwnerName, string ClientName);

public record RentPropertyOption(long Id, string Name, decimal MonthlyPayment, long IdOwner, string OwnerName);

// BusyOwners: dueños con los que ya tiene una renta activa
public record RentClientOption(long Id, string Name, List<long> BusyOwners);
