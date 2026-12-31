using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using PropertyManagement.Data;
using PropertyManagement.Models;
using PropertyManagement.Services;

namespace PropertyManagement.Tests;

// Base SQLite en un archivo temporal, distinta para cada prueba
public sealed class TestDatabase : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"pm-{Guid.NewGuid():N}.db");

    public string ConnectionString => $"Data Source={_path}";

    public TestDatabase()
    {
        using var context = CreateContext();
        context.Database.EnsureCreated();
    }

    public ApplicationDBContext CreateContext()
    {
        return new ApplicationDBContext(new DbContextOptionsBuilder<ApplicationDBContext>().UseSqlite(ConnectionString).Options);
    }

    public long AddClient(string email)
    {
        using var context = CreateContext();
        var client = new UserClient { Name = "Ana", LastNamePaternal = "López", Email = email, Password = "x" };
        context.Clients.Add(client);
        context.SaveChanges();
        return client.IdUser;
    }

    // Sin dueño indicado, es del primer administrador
    public long AddProperty(string name = "Casa", long? owner = null)
    {
        using var context = CreateContext();
        var property = new Property { Type = PropertyType.HOUSE, Name = name, Description = "Centro", MonthlyPayment = 500, IdOwner = owner ?? FirstAdmin(context) };
        context.Properties.Add(property);
        context.SaveChanges();
        return property.IdProperty;
    }

    private static long FirstAdmin(ApplicationDBContext context)
    {
        var admin = context.Admins.OrderBy(a => a.IdUser).FirstOrDefault();
        if (admin == null)
        {
            admin = new UserAdmin { Name = "Dueño", LastNamePaternal = "Uno", Email = "dueno@x.y", Password = "x" };
            context.Admins.Add(admin);
            context.SaveChanges();
        }
        return admin.IdUser;
    }

    // Simula que el tiempo pasó: las rentas no se pueden registrar con una fecha pasada
    public async Task MoveRentAsync(long rentId, DateTime start, DateTime finish)
    {
        using var context = CreateContext();
        var rent = context.Rents.Single(r => r.IdRent == rentId);
        (rent.StartDate, rent.FinishDate) = (start, finish);
        await context.SaveChangesAsync();
        await DebtCalculator.UpdateAsync(context, rent.IdClient);
    }

    public decimal DebtOf(long clientId)
    {
        using var context = CreateContext();
        return context.Clients.Single(c => c.IdUser == clientId).Debt;
    }

    public PropertyState StateOf(long propertyId)
    {
        using var context = CreateContext();
        return context.Properties.Single(p => p.IdProperty == propertyId).State;
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }
}
