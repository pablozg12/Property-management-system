using System.ComponentModel.DataAnnotations.Schema;
namespace PropertyManagement.Models;

    // Relación entre un cliente y un administrador. Sin ella, el administrador no puede ver al cliente
    public class ClientLink{
        public long IdClient {get; set;}

        [ForeignKey("IdClient")]
        public UserClient Client {get; set;} = null!;

        public long IdAdmin {get; set;}

        [ForeignKey("IdAdmin")]
        public UserAdmin Admin {get; set;} = null!;

        // Este administrador no quiere rentarle. No afecta a los demás
        public bool IsBlocked {get; set;}
    }
