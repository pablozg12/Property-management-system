using Microsoft.EntityFrameworkCore;
using PropertyManagement.Models;
using PropertyManagement.Services;

namespace PropertyManagement.Data
{
    public class ApplicationDBContext : DbContext
    {
        private readonly AccessScope? _scope;

        public ApplicationDBContext(DbContextOptions<ApplicationDBContext> options, AccessScope? scope = null) : base(options)
        {
            _scope = scope;
        }

        // Se consultan en cada petición a la base de datos, no al crear el contexto
        public bool SeesAll => _scope == null || _scope.SeesAll;
        public long CurrentUserId => _scope?.UserId ?? 0;

        public DbSet<User> Users { get; set; } = null!;

        public DbSet<UserAdmin> Admins { get; set; } = null!;
        public DbSet<UserClient> Clients { get; set; } = null!;

        public DbSet<ClientLink> ClientLinks { get; set; } = null!;

        public DbSet<Building> Buildings { get; set; } = null!;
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

            // Cada administrador ve solo lo de su negocio. Estos filtros se aplican solos a todas las consultas;
            // las pocas que necesitan verlo todo usan IgnoreQueryFilters
            modelBuilder.Entity<User>().HasQueryFilter(u => SeesAll || u.IdUser == CurrentUserId
                || ClientLinks.Any(l => l.IdClient == u.IdUser && l.IdAdmin == CurrentUserId));
            modelBuilder.Entity<ClientLink>().HasQueryFilter(l => SeesAll || l.IdAdmin == CurrentUserId);
            modelBuilder.Entity<Building>().HasQueryFilter(b => SeesAll || b.IdOwner == CurrentUserId);
            modelBuilder.Entity<Property>().HasQueryFilter(p => SeesAll || p.IdOwner == CurrentUserId);
            modelBuilder.Entity<Rent>().HasQueryFilter(r => SeesAll || r.Property.IdOwner == CurrentUserId);
            modelBuilder.Entity<Payment>().HasQueryFilter(p => SeesAll || p.Rent.Property.IdOwner == CurrentUserId);
            modelBuilder.Entity<DepositDeduction>().HasQueryFilter(d => SeesAll || d.Rent.Property.IdOwner == CurrentUserId);

            modelBuilder.Entity<ClientLink>().HasKey(l => new { l.IdClient, l.IdAdmin });

            modelBuilder.Entity<ClientLink>()
                .HasOne(l => l.Client)
                .WithMany(c => c.Links)
                .HasForeignKey(l => l.IdClient)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ClientLink>()
                .HasOne(l => l.Admin)
                .WithMany()
                .HasForeignKey(l => l.IdAdmin)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Property>()
                .HasOne(p => p.Owner)
                .WithMany()
                .HasForeignKey(p => p.IdOwner)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Building>()
                .HasOne(b => b.Owner)
                .WithMany()
                .HasForeignKey(b => b.IdOwner)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Property>()
                .HasOne(p => p.Building)
                .WithMany(b => b.Apartments)
                .HasForeignKey(p => p.IdBuilding)
                .OnDelete(DeleteBehavior.Restrict);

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