using System.ComponentModel.DataAnnotations;
using PropertyManagement.Models;

namespace PropertyManagement.ViewModels;

// Descuentos del depósito al cancelar una renta. Lo que se deja vacío no se descuenta
public class SettleDepositViewModel : IValidatableObject
{
    private const string AmountError = "Escribe un importe válido.";

    [Display(Name = "Daños ($)")]
    [Range(0, 99999999.99, ErrorMessage = AmountError)]
    public decimal? Damage { get; set; }

    [Display(Name = "Descripción de los daños")]
    [StringLength(1000, ErrorMessage = "La descripción no puede superar los 1000 caracteres.")]
    public string? DamageDetails { get; set; }

    [Display(Name = "Luz ($)")]
    [Range(0, 99999999.99, ErrorMessage = AmountError)]
    public decimal? Electricity { get; set; }

    [Display(Name = "Agua ($)")]
    [Range(0, 99999999.99, ErrorMessage = AmountError)]
    public decimal? Water { get; set; }

    [Display(Name = "Limpieza ($)")]
    [Range(0, 99999999.99, ErrorMessage = AmountError)]
    public decimal? Cleaning { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(DamageDetails) && (Damage ?? 0) == 0)
        {
            yield return new ValidationResult("Escribe el importe de los daños.", [nameof(Damage)]);
        }
    }

    public List<DepositDeduction> ToDeductions()
    {
        var amounts = new (DeductionConcept Concept, decimal? Amount, string? Details)[]
        {
            (DeductionConcept.DAMAGE, Damage, DamageDetails),
            (DeductionConcept.ELECTRICITY, Electricity, null),
            (DeductionConcept.WATER, Water, null),
            (DeductionConcept.CLEANING, Cleaning, null)
        };

        return amounts.Where(a => a.Amount > 0)
            .Select(a => new DepositDeduction { Concept = a.Concept, Amount = a.Amount!.Value, Details = a.Details?.Trim() ?? "" })
            .ToList();
    }
}

public class SettleDepositPageViewModel
{
    public RentDetailsViewModel Details { get; set; } = null!;
    public SettleDepositViewModel Form { get; set; } = new();
}
