using System.Globalization;
using PropertyManagement.Models;

namespace PropertyManagement.ViewModels;

// Resumen de una renta
public class RentDetailsViewModel
{
    private static readonly CultureInfo Mexico = CultureInfo.GetCultureInfo("es-MX");

    public Rent Rent { get; set; } = null!;
    public string ClientName { get; set; } = string.Empty;
    public DateTime? NextChargeDate { get; set; }

    // Lo que se debe hoy de la renta; negativo si hay pagos por adelantado
    public decimal Balance { get; set; }

    public decimal DeductionsTotal => Rent.DepositDeductions.Sum(d => d.Amount);

    public static string Money(decimal amount) => amount.ToString("C", Mexico);
    public static string Date(DateTime date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
}
