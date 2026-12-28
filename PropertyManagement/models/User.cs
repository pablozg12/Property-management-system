using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace PropertyManagement.Models;

    public class User{
        [Key]
        public long IdUser {get; set;}

        [Required, MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public string FullName => $"{Name} {LastNamePaternal} {LastNameMaternal}".Trim();

        [Required, MaxLength(100)]
        public string LastNamePaternal { get; set; } = string.Empty;

        public string? LastNameMaternal { get; set; }

        [MaxLength(20)]
        public string? PhoneNum { get; set; }

        [Required, EmailAddress, MaxLength(150)]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string Password { get; set; } = string.Empty;
    }