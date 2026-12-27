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

        // Meses que hay que cumplir para no perder el depósito. Se elige al hacer el contrato
        public int MinimumMonths {get; set;} = 6;

        // Pago de cada mes
        [Column(TypeName = "decimal(10,2)")]
        public decimal Amount {get; set;}

        // Depósito entregado al firmar: equivale a un mes y no cuenta como pago de la renta
        [Column(TypeName = "decimal(10,2)")]
        public decimal Deposit {get; set;}

        // Parte del depósito que se devuelve al cliente al liquidarlo
        [Column(TypeName = "decimal(10,2)")]
        public decimal DepositRefund {get; set;}

        // Sin fecha: el depósito aún no se ha liquidado
        public DateTime? DepositSettledAt {get; set;}

        public List<DepositDeduction> DepositDeductions {get; set;} = new();

        public RentState State {get; set;} = RentState.ACTIVE;
    }