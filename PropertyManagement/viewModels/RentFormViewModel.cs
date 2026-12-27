using System.ComponentModel.DataAnnotations;
using PropertyManagement.Models;

namespace PropertyManagement.ViewModels;

public class RentFormViewModel : IValidatableObject
{
    // Vacío al registrar una renta; con valor al editarla
    public long? Id { get; set; }

    [Display(Name = "Propiedad")]
    public long? IdProperty { get; set; }

    [Display(Name = "Fecha de inicio")]
    [DataType(DataType.Date)]
    [Range(typeof(DateTime), "2000-01-01", "2100-12-31", ParseLimitsInInvariantCulture = true, ErrorMessage = "Escribe una fecha de inicio válida.")]
    public DateTime? StartDate { get; set; }

    [Display(Name = "Fin del contrato")]
    [DataType(DataType.Date)]
    [Required(ErrorMessage = "La fecha de fin es obligatoria.")]
    [Range(typeof(DateTime), "2000-01-01", "2100-12-31", ParseLimitsInInvariantCulture = true, ErrorMessage = "Escribe una fecha de fin válida.")]
    public DateTime? FinishDate { get; set; }

    [Display(Name = "Periodo mínimo")]
    public int? MinimumMonths { get; set; }

    [Display(Name = "Cliente")]
    public long? IdClient { get; set; }

    [Display(Name = "Forma de pago")]
    [EnumDataType(typeof(PayMethod), ErrorMessage = "Elige una forma de pago válida.")]
    public PayMethod? PayMethod { get; set; }

    // Al editar, los campos bloqueados no se envían y conservan su valor
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Id != null) yield break;

        if (IdProperty == null) yield return new ValidationResult("Elige una propiedad.", [nameof(IdProperty)]);
        if (StartDate == null) yield return new ValidationResult("La fecha de inicio es obligatoria.", [nameof(StartDate)]);
        if (MinimumMonths == null) yield return new ValidationResult("Elige un periodo mínimo.", [nameof(MinimumMonths)]);
        if (IdClient == null) yield return new ValidationResult("Elige un cliente.", [nameof(IdClient)]);
        if (PayMethod == null) yield return new ValidationResult("Elige una forma de pago.", [nameof(PayMethod)]);
    }
}
