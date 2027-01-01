using System.ComponentModel.DataAnnotations;
using PropertyManagement.Models;

namespace PropertyManagement.ViewModels;

// Formulario único de propiedades. El tipo decide qué se guarda:
// - Casa o local: una propiedad con su precio.
// - Departamento, al agregar: el edificio con todos sus departamentos.
// - Departamento, al editar: el edificio (IsBuilding) o uno de sus departamentos
public class PropertyFormViewModel : IValidatableObject
{
    // Vacío al agregar. Es el Id del edificio si IsBuilding, o el de la propiedad si no
    public long? Id { get; set; }
    public bool IsBuilding { get; set; }

    [Display(Name = "Tipo")]
    [Required(ErrorMessage = "Elige un tipo.")]
    [EnumDataType(typeof(PropertyType), ErrorMessage = "Elige un tipo válido.")]
    public PropertyType? Type { get; set; }

    [Display(Name = "Nombre")]
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "El nombre no puede superar los 100 caracteres.")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Descripción")]
    [Required(ErrorMessage = "La descripción es obligatoria.")]
    [StringLength(1000, ErrorMessage = "La descripción no puede superar los 1000 caracteres.")]
    public string Description { get; set; } = string.Empty;

    [Display(Name = "Monto por mes ($)")]
    [Range(0.01, 99999999.99, ErrorMessage = "El monto debe ser mayor que cero.")]
    public decimal? MonthlyPayment { get; set; }

    [Display(Name = "Monto por día ($, opcional)")]
    [Range(0.01, 99999999.99, ErrorMessage = "El monto debe ser mayor que cero.")]
    public decimal? DailyPayment { get; set; }

    [Display(Name = "Zona o colonia")]
    [StringLength(100, ErrorMessage = "La zona no puede superar los 100 caracteres.")]
    public string? Zone { get; set; }

    [Display(Name = "Dirección")]
    [StringLength(200, ErrorMessage = "La dirección no puede superar los 200 caracteres.")]
    public string? Address { get; set; }

    // Solo se tiene en cuenta si lo envía el superadmin
    [Display(Name = "Dueño")]
    public long? IdOwner { get; set; }

    // Edificio de un departamento: permite moverlo a otro
    [Display(Name = "Edificio")]
    public long? IdBuilding { get; set; }

    // Departamentos del edificio
    public List<ApartmentFormViewModel> Apartments { get; set; } = new();

    // Fotos nuevas: se añaden a las que ya tiene
    public List<IFormFile> Photos { get; set; } = new();

    // Rutas de las fotos que se quitan al guardar
    public List<string> RemovedPhotos { get; set; } = new();

    // Solo para mostrar: los llena el controlador, el formulario no los envía
    public List<string> CurrentPhotos { get; set; } = new();
    public List<OwnerOption> Owners { get; set; } = new();
    public List<OwnerOption> Buildings { get; set; } = new();

    // Por qué no se puede eliminar; null si se puede
    public string? DeleteProblem { get; set; }

    public bool SavesBuilding => IsBuilding || (Id == null && Type == PropertyType.APARTMENT);
    public bool IsApartment => !IsBuilding && Id != null && Type == PropertyType.APARTMENT;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!SavesBuilding && MonthlyPayment == null) yield return new ValidationResult("El monto es obligatorio.", [nameof(MonthlyPayment)]);
        if (!IsApartment && string.IsNullOrWhiteSpace(Zone)) yield return new ValidationResult("Escribe la zona o colonia.", [nameof(Zone)]);
        if (!IsApartment && string.IsNullOrWhiteSpace(Address)) yield return new ValidationResult("Escribe la dirección.", [nameof(Address)]);
    }
}

// Un departamento dentro del formulario de su edificio
public class ApartmentFormViewModel
{
    // Vacío si es nuevo
    public long? Id { get; set; }

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "Máximo {1} caracteres.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "El monto es obligatorio.")]
    [Range(0.01, 99999999.99, ErrorMessage = "El monto debe ser mayor que cero.")]
    public decimal? MonthlyPayment { get; set; }

    [Display(Name = "Monto por día ($, opcional)")]
    [Range(0.01, 99999999.99, ErrorMessage = "El monto debe ser mayor que cero.")]
    public decimal? DailyPayment { get; set; }

    [Required(ErrorMessage = "La descripción es obligatoria.")]
    [StringLength(1000, ErrorMessage = "Máximo {1} caracteres.")]
    public string Description { get; set; } = string.Empty;
}
