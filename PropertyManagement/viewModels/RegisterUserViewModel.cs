using System.ComponentModel.DataAnnotations;

namespace PropertyManagement.ViewModels;

// Solo contiene los campos que el formulario puede enviar (evita que se modifiquen Debt, State, etc.)
public class UserDataViewModel
{
    [Display(Name = "Nombre")]
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "Máximo {1} caracteres.")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Apellido Paterno")]
    [Required(ErrorMessage = "El apellido paterno es obligatorio.")]
    [StringLength(100, ErrorMessage = "Máximo {1} caracteres.")]
    public string LastNamePaternal { get; set; } = string.Empty;

    [Display(Name = "Apellido Materno")]
    [StringLength(100, ErrorMessage = "Máximo {1} caracteres.")]
    public string? LastNameMaternal { get; set; }

    [Display(Name = "Teléfono")]
    [Phone(ErrorMessage = "El teléfono no es válido.")]
    [StringLength(20, ErrorMessage = "Máximo {1} caracteres.")]
    public virtual string? PhoneNum { get; set; }

    [Display(Name = "Correo Electrónico")]
    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "El correo no es válido.")]
    [StringLength(150, ErrorMessage = "Máximo {1} caracteres.")]
    public string Email { get; set; } = string.Empty;
}

// Alta de un cliente o administrador
public class RegisterUserViewModel : UserDataViewModel
{
    [Display(Name = "Contraseña")]
    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "Debe tener entre {2} y {1} caracteres.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;
}

// Alta de un administrador
public class RegisterAdminViewModel : RegisterUserViewModel
{
    [Display(Name = "Superadministrador")]
    public bool IsSuperAdmin { get; set; }
}

// Edición de un administrador
public class EditAdminViewModel : UserDataViewModel
{
    public long Id { get; set; }

    [Display(Name = "Superadministrador")]
    public bool IsSuperAdmin { get; set; }

    [Display(Name = "Contraseña nueva")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "Debe tener entre {2} y {1} caracteres.")]
    [DataType(DataType.Password)]
    public string? NewPassword { get; set; }
}

// Alta de un cliente: además pide la INE
public class RegisterClientViewModel : RegisterUserViewModel
{
    [Display(Name = "INE, frente")]
    [Required(ErrorMessage = "Sube la foto del frente de la INE.")]
    public IFormFile? IdFront { get; set; }

    [Display(Name = "INE, reverso")]
    [Required(ErrorMessage = "Sube la foto del reverso de la INE.")]
    public IFormFile? IdBack { get; set; }
}

// Edición de un cliente. La contraseña no se cambia aquí
public class EditClientViewModel : UserDataViewModel
{
    public long Id { get; set; }

    // Negocios que pueden ver al cliente. Solo se tiene en cuenta si lo envía el superadmin
    public List<long> AdminIds { get; set; } = new();

    // Opcionales: si no se eligen, se conserva la INE que ya tiene
    [Display(Name = "INE, frente")]
    public IFormFile? IdFront { get; set; }

    [Display(Name = "INE, reverso")]
    public IFormFile? IdBack { get; set; }
}
