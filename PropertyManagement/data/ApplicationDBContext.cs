using Microsoft.EntityFrameworkCore;
using PropertyManagement.models; 

namespace PropertyManagement.data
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

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<User>()
                .HasIndex(u => u.email)
                .IsUnique();

            // No borrar en cascada: el historial de rentas y pagos se conserva
            modelBuilder.Entity<Rent>()
                .HasOne(r => r.property)
                .WithMany()
                .HasForeignKey(r => r.IdProperty)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Rent>()
                .HasOne(r => r.Client)
                .WithMany(c => c.rents)
                .HasForeignKey(r => r.IdClient)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Payment>()
                .HasOne(p => p.rent)
                .WithMany()
                .HasForeignKey(p => p.IdRent)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<User>()
                .HasDiscriminator<string>("Discriminator")
                .HasValue<User>("User")             // Tipo base si aplica
                .HasValue<UserClient>("UserClient") // O como se llame tu clase de cliente
                .HasValue<UserAdmin>("UserAdmin");  // El discriminador exacto que pusiste en la BD
        }
    }
}