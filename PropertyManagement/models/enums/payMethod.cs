using System.ComponentModel.DataAnnotations;
namespace PropertyManagement.Models;

public enum PayMethod{
    [Display(Name = "Transferencia")]
    TRANSFER,

    [Display(Name = "Efectivo")]
    CASH
}
