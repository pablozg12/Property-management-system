using System.ComponentModel.DataAnnotations;

namespace PropertyManagement.ViewModels;

//Registro que llena el cliente
public class SignUpViewModel : RegisterClientViewModel{
    [Required(ErrorMessage = "El teléfono es obligatorio.")]
    public override string? PhoneNum { get; set; }

    [Display(Name = "Repite contraseña")]
    [Required(ErrorMessage = "Escribe otra vez la contraseña.")]
    [Compare(nameof(Password), ErrorMessage = "Las contraseñas no coindicen.")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = string.Empty;
}