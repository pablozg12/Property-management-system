using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace PropertyManagement.Models;

    public class Payment{
        [Key]
        public long IdPayment {get; set;}

        public DateTime PayDate {get; set;}

        [Column(TypeName = "decimal(10,2)")]
        public decimal Amount {get; set;}

        [Column(TypeName = "decimal(10,2)")]
        public decimal Residue {get; set;}

        public string Details {get; set;} = string.Empty;

        public long IdRent {get; set;}

        [ForeignKey("IdRent")]
        public Rent Rent {get; set;} = null!;

        public PayMethod PayMethod {get; set;}
    }