using System.ComponentModel.DataAnnotations;
namespace PropertyManagement.Models;

public enum PropertyType{
    [Display(Name = "Departamento")]
    APARTMENT,

    [Display(Name = "Casa")]
    HOUSE,

    [Display(Name = "Local")]
    COMMERCIAL
}
