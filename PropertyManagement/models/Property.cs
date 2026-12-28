using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace PropertyManagement.Models;

    public class Property{
        [Key]
        public long IdProperty {get; set;}

        // Administrador dueño: solo él y el superadmin ven la propiedad y sus rentas
        public long IdOwner {get; set;}

        [ForeignKey("IdOwner")]
        public UserAdmin Owner {get; set;} = null!;

        [Required, MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public PropertyType Type { get; set; }

        [Column(TypeName = "decimal(10,2)")]
        public decimal MonthlyPayment { get; set; }

        public string? Description { get; set; }

        public ICollection<string> PhotoPaths { get; set; } = new List<string>();

        public PropertyState State {get; set;} = PropertyState.AVAILABLE;
    }