using System.ComponentModel.DataAnnotations;
namespace PropertyManagement.Models;

public enum DeductionConcept{
    [Display(Name = "Daños")]
    DAMAGE,

    [Display(Name = "Luz")]
    ELECTRICITY,

    [Display(Name = "Agua")]
    WATER,

    [Display(Name = "Limpieza")]
    CLEANING
}
