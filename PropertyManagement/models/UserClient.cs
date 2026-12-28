using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace PropertyManagement.Models;

    public class UserClient : User{

        [Column(TypeName = "decimal(10,2)")]
        public decimal Debt { get; set; } 

        // Opcional: todavía no hay pantalla para subir la foto
        public string? PhotoPath { get; set; }

        // INE por los dos lados: nombre del archivo cifrado. Vacío en los clientes registrados antes de pedirla
        [MaxLength(50)]
        public string? IdFrontFile { get; set; }

        [MaxLength(50)]
        public string? IdBackFile { get; set; }

        public ClientState State {get; set;} = ClientState.AVAILABLE;

        public ICollection<Rent> Rents { get; set; } = new List<Rent>();
    }