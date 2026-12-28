using System.ComponentModel.DataAnnotations;
using PropertyManagement.Models;

namespace PropertyManagement.ViewModels;

public class PropertyFormViewModel
{
    // Vacío al agregar una propiedad; con valor al editarla
    public long? Id { get; set; }

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "El nombre no puede superar los 100 caracteres.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Elige un tipo.")]
    [EnumDataType(typeof(PropertyType), ErrorMessage = "Elige un tipo válido.")]
    public PropertyType? Type { get; set; }

    [Required(ErrorMessage = "El monto es obligatorio.")]
    [Range(0.01, 99999999.99, ErrorMessage = "El monto debe ser mayor que cero.")]
    public decimal? MonthlyPayment { get; set; }

    [Required(ErrorMessage = "La descripción es obligatoria.")]
    [StringLength(1000, ErrorMessage = "La descripción no puede superar los 1000 caracteres.")]
    public string Description { get; set; } = string.Empty;

    // Dueño de la propiedad. Solo se tiene en cuenta si lo envía el superadmin
    public long? IdOwner { get; set; }

    // Fotos nuevas: se añaden a las que ya tiene
    public List<IFormFile> Photos { get; set; } = new();

    // Rutas de las fotos que se quitan al guardar
    public List<string> RemovedPhotos { get; set; } = new();
}
