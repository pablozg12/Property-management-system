using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace PropertyManagement.models;

    public class UserClient : User{

        [Column(TypeName = "decimal(10,2)")]
        public decimal debt { get; set; } 

        [Required]
        public string? photoRute { get; set; }

        public clientState state {get; set;} = clientState.AVAILABLE;

        public ICollection<Rent> rents { get; set; } = new List<Rent>();
    }