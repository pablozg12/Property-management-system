using Microsoft.EntityFrameworkCore;
using PropertyManagement.Models;

namespace PropertyManagement.Data
{
    public class ApplicationDBContext : DbContext
    {
        public ApplicationDBContext(DbContextOptions<ApplicationDBContext> options) : base(options)
        {
        }
        public DbSet<User> Users { get; set; } = null!;

        public DbSet<UserAdmin> Admins { get; set; } = null!;
        public DbSet<UserClient> Clients { get; set; } = null!;

        public DbSet<Property> Properties { get; set; } = null!;
        public DbSet<Rent> Rents { get; set; } = null!;
        public DbSet<Payment> Payments { get; set; } = null!;
        public DbSet<DepositDeduction> DepositDeductions { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique()
                .HasDatabaseName("IX_Users_email"); // MariaDB falla si se renombra un índice cambiando solo mayúsculas

            // No borrar en cascada: el historial de rentas y pagos se conserva
            modelBuilder.Entity<Rent>()
                .HasOne(r => r.Property)
                .WithMany()
                .HasForeignKey(r => r.IdProperty)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Rent>()
                .HasOne(r => r.Client)
                .WithMany(c => c.Rents)
                .HasForeignKey(r => r.IdClient)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Payment>()
                .HasOne(p => p.Rent)
                .WithMany()
                .HasForeignKey(p => p.IdRent)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<DepositDeduction>()
                .HasOne(d => d.Rent)
                .WithMany(r => r.DepositDeductions)
                .HasForeignKey(d => d.IdRent)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<User>()
                .HasDiscriminator<string>("Discriminator")
                .HasValue<User>("User")
                .HasValue<UserClient>("UserClient")
                .HasValue<UserAdmin>("UserAdmin");
        }
    }
}