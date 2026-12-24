using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace PropertyManagement.Models;

    public class Rent{
        [Key]
        public long IdRent {get; set;}

        public long IdProperty {get; set;}

        [ForeignKey("IdProperty")]
        public Property Property {get; set;} = null!;

        public long IdClient { get; set; }

        [ForeignKey("IdClient")]
        public UserClient Client { get; set; } = null!;

        public DateTime StartDate {get; set;}
        public DateTime FinishDate {get; set;}

        // Pago de cada mes
        [Column(TypeName = "decimal(10,2)")]
        public decimal Amount {get; set;}

        public RentState State {get; set;} = RentState.ACTIVE;
    }