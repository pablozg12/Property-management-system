using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace PropertyManagement.Models;

    // Edificio: agrupa departamentos. No se renta ni tiene precio; eso es de cada departamento
    public class Building{
        // Edificio al que van los departamentos que no indican uno
        public const string DefaultName = "Sin edificio";

        [Key]
        public long IdBuilding {get; set;}

        // También es el dueño de todos sus departamentos
        public long IdOwner {get; set;}

        [ForeignKey("IdOwner")]
        public UserAdmin Owner {get; set;} = null!;

        [Required, MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        // Colonia o zona: es lo que se muestra a quien todavía no renta
        [MaxLength(100)]
        public string? Zone { get; set; }

        [MaxLength(200)]
        public string? Address { get; set; }

        public string? Description { get; set; }

        public ICollection<string> PhotoPaths { get; set; } = new List<string>();

        public ICollection<Property> Apartments { get; set; } = new List<Property>();
    }
