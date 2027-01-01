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

        // Solo los departamentos tienen edificio, y siempre es del mismo dueño
        public long? IdBuilding {get; set;}

        [ForeignKey("IdBuilding")]
        public Building? Building {get; set;}

        [Required, MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public string DisplayName => Building == null || Building.Name == Building.DefaultName ? Name : $"{Building.Name} - {Name}";

        public PropertyType Type { get; set; }

        [Column(TypeName = "decimal(10,2)")]
        public decimal MonthlyPayment { get; set; }

        [Column(TypeName = "decimal(10,2)")]
        public decimal? DailyPayment { get; set; }

        public string? Description { get; set; }

        // Para casas y locales. Los departamentos usan la zona y la dirección de su edificio
        [MaxLength(100)]
        public string? Zone { get; set; }

        [MaxLength(200)]
        public string? Address { get; set; }

        public ICollection<string> PhotoPaths { get; set; } = new List<string>();

        public PropertyState State {get; set;} = PropertyState.AVAILABLE;
    }