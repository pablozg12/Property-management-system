using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace PropertyManagement.Models;

    // Descuento aplicado al depósito al evaluar el departamento
    public class DepositDeduction{
        [Key]
        public long IdDeduction {get; set;}

        public long IdRent {get; set;}

        [ForeignKey("IdRent")]
        public Rent Rent {get; set;} = null!;

        public DeductionConcept Concept {get; set;}

        [Column(TypeName = "decimal(10,2)")]
        public decimal Amount {get; set;}

        public string Details {get; set;} = string.Empty;
    }
