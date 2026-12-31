using System.ComponentModel.DataAnnotations;
using PropertyManagement.Models;

namespace PropertyManagement.ViewModels;

public class BuildingFormViewModel
{
    public long? Id { get; set; }

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "El nombre no puede superar los 100 caracteres.")]
    [Display(Name = "Nombre")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Escribe la zona o colonia.")]
    [StringLength(100, ErrorMessage = "La zona no puede superar los 100 caracteres.")]
    public String? Zone { get; set; }

    [Required(ErrorMessage = "Escribe la dirección.")]
    [StringLength(200, ErrorMessage = "La dirección no puede superar los 200 caracteres.")]
    public string? Address { get; set; }

    [Required(ErrorMessage = "La descripción es obligatoria.")]
    [StringLength(1000, ErrorMessage = "La descripción no puede superar los 1000 caracteres.")]
    public string? Description { get; set; } = string.Empty;

    [Display(Name = "Dueño")]
    public long? IdOwner { get; set; }

    [Display(Name = "Agregar fotos")]
    public List<IFormFile> Photos { get; set; } = new();

    public List<string> RemovedPhotos { get; set; } = new();

    public List<string> CurrentPhotos { get; set; } = new();
    public List<OwnerOption> Owners { get; set; } = new();
}