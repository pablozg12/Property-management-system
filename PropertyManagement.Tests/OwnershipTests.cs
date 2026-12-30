using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using PropertyManagement.Data;
using PropertyManagement.Models;
using PropertyManagement.Services;

namespace PropertyManagement.Tests;

// Dos dueños, Eva y Raúl: ninguno debe ver ni cambiar lo del otro
public sealed class OwnershipTests : IDisposable
{
    private readonly TestDatabase _db = new();
    private readonly long _super, _eva, _raul;

    public OwnershipTests()
    {
        using var context = _db.CreateContext();
        long Add(string name, bool super)
        {
            var admin = new UserAdmin { Name = name, LastNamePaternal = "P", Email = $"{name}@x.y", Password = "x", IsSuperAdmin = super };
            context.Admins.Add(admin);
            context.SaveChanges();
            return admin.IdUser;
        }
        (_super, _eva, _raul) = (Add("super", true), Add("eva", false), Add("raul", false));
    }

    public void Dispose() => _db.Dispose();

    // Contexto con la sesión de un usuario, como en una petición
    private ApplicationDBContext As(long userId, params string[] roles)
    {
        var claims = roles.Select(r => new Claim(ClaimTypes.Role, r)).Append(new Claim(ClaimTypes.NameIdentifier, userId.ToString()));
        var http = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")) };
        return new ApplicationDBContext(
            new DbContextOptionsBuilder<ApplicationDBContext>().UseSqlite(_db.ConnectionString).Options,
            new AccessScope(new FixedAccessor(http)));
    }

    private sealed class FixedAccessor(HttpContext http) : IHttpContextAccessor
    {
        public HttpContext? HttpContext { get => http; set { } }
    }

    private ApplicationDBContext AsAdmin(long id) => As(id, Roles.Admin);
    private ApplicationDBContext AsSuper() => As(_super, Roles.Admin, Roles.SuperAdmin);

    private static async Task<long> RegisterAsync(ApplicationDBContext context, string email) =>
        (await new UserService(context).RegisterClientAsync(new UserClient
        {
            Name = "Ana", LastNamePaternal = "Paz", Email = email, Password = "x", IdFrontFile = "f", IdBackFile = "b"
        })).IdUser;

    private static async Task<long> RentAsync(ApplicationDBContext context, long client, long property)
    {
        var rent = new Rent { IdClient = client, IdProperty = property, Amount = 500, StartDate = DateTime.Today, FinishDate = DateTime.Today.AddMonths(6) };
        await new RentService(context).AddRentAsync(rent);
        return rent.IdRent;
    }

    private void Link(long client, long admin)
    {
        using var context = _db.CreateContext();
        context.ClientLinks.Add(new ClientLink { IdClient = client, IdAdmin = admin });
        context.SaveChanges();
    }

    [Fact]
    public async Task AdminsOnlySeeTheirOwnBusiness()
    {
        var property = _db.AddProperty("De Eva", _eva);
        using var eva = AsAdmin(_eva);
        var client = await RegisterAsync(eva, "ana@x.y");
        var rent = await RentAsync(eva, client, property);

        foreach (var context in new[] { AsAdmin(_raul), As(client, Roles.Client), As(0) })
        {
            using (context)
            {
                Assert.Empty(await new PropertyService(context).GetAllPropertiesAsync());
                Assert.Empty(await new RentService(context).GetActiveRentsAsync());
                Assert.Null(await new RentService(context).GetRentDetailsAsync(rent));
                Assert.Empty(context.Payments);
                Assert.Empty(context.ClientLinks);
                Assert.Empty(context.Clients.Where(c => c.IdUser != context.CurrentUserId));
            }
        }

        using var own = AsAdmin(_eva);
        Assert.Equal("eva P", Assert.Single(await new RentService(own).GetActiveRentsAsync()).Property.Owner.FullName);
        Assert.Equal(client, Assert.Single(await new UserService(own).GetClientsAsync()).IdUser);
        using var super = AsSuper();
        Assert.Single(await new RentService(super).GetActiveRentsAsync());
        Assert.Single(await new UserService(super).GetClientsAsync());
    }

    [Fact]
    public async Task AdminsCannotChangeOtherBusinesses()
    {
        var property = _db.AddProperty("De Eva", _eva);
        long client, rent;
        using (var eva = AsAdmin(_eva))
        {
            client = await RegisterAsync(eva, "ana@x.y");
            rent = await RentAsync(eva, client, property);
        }
        var free = _db.AddProperty("Libre de Eva", _eva);

        using var raul = AsAdmin(_raul);
        var (rents, properties, users) = (new RentService(raul), new PropertyService(raul), new UserService(raul));
        var changes = new Property { IdProperty = property, Name = "X", MonthlyPayment = 1, IdOwner = _raul };
        Assert.False(await properties.UpdatePropertyAsync(changes));
        Assert.False(await properties.ChangePropertyStateAsync(free, PropertyState.NOT_AVAILABLE));
        Assert.False(await rents.UpdateRentAsync(rent, null, DateTime.Today.AddYears(1), null, null));
        Assert.False(await rents.ChangeRentStateAsync(rent, RentState.NOT_ACTIVE));
        Assert.False(await users.ChangeClientStateAsync(client, ClientState.NOT_AVAILABLE));
        Assert.False(await users.UpdateClientAsync(new UserClient { IdUser = client, Name = "X", LastNamePaternal = "X", Email = "x@x.y" }, []));
        await Assert.ThrowsAsync<InvalidOperationException>(() => rents.FinishAndSettleAsync(rent, []));
        await Assert.ThrowsAsync<InvalidOperationException>(() => new PaymentService(raul).AddPaymentAsync(new Payment { IdRent = rent, Amount = 1 }));
        await Assert.ThrowsAsync<InvalidOperationException>(() => RentAsync(raul, client, _db.AddProperty("De Raúl", _raul))); // cliente ajeno
        var own = await RegisterAsync(raul, "luis@x.y");
        await Assert.ThrowsAsync<InvalidOperationException>(() => RentAsync(raul, own, free)); // propiedad ajena
        await Assert.ThrowsAsync<InvalidOperationException>(() => RegisterAsync(raul, "ana@x.y")); // el correo es único en todo el sistema

        // Tampoco puede registrar una propiedad a nombre de otro
        await properties.AddPropertyAsync(new Property { Name = "Nueva", Description = "D", MonthlyPayment = 1, IdOwner = _eva });
        using var all = _db.CreateContext();
        Assert.Equal(_raul, all.Properties.Single(p => p.Name == "Nueva").IdOwner);
        Assert.Equal(_eva, all.Properties.Single(p => p.IdProperty == property).IdOwner);
    }

    [Fact]
    public async Task ClientsCanRentFromSeveralOwnersWithSeparateDebts()
    {
        long client;
        using (var eva = AsAdmin(_eva))
        {
            client = await RegisterAsync(eva, "ana@x.y");
            var rent = await RentAsync(eva, client, _db.AddProperty("De Eva", _eva));
            await _db.MoveRentAsync(rent, DateTime.Today.AddMonths(-2), DateTime.Today.AddMonths(6));
            await Assert.ThrowsAsync<InvalidOperationException>(() => RentAsync(eva, client, _db.AddProperty("Otra de Eva", _eva)));
        }
        Link(client, _raul);
        using (var raul = AsAdmin(_raul))
        {
            await RentAsync(raul, client, _db.AddProperty("De Raúl", _raul));
        }

        async Task<decimal> DebtSeenBy(ApplicationDBContext context)
        {
            using (context)
            {
                var service = new UserService(context);
                return (await service.GetDebtsAsync(await service.GetClientsAsync()))[client];
            }
        }
        Assert.Equal(1000, await DebtSeenBy(AsAdmin(_eva)));
        Assert.Equal(0, await DebtSeenBy(AsAdmin(_raul)));
        Assert.Equal(1000, await DebtSeenBy(AsSuper()));
        Assert.Equal(1000, _db.DebtOf(client)); // la renta de Raúl no borró la deuda con Eva
    }

    [Fact]
    public async Task SharedClientsAreEditedBySuperAdminAndBlockedPerBusiness()
    {
        long client;
        using (var eva = AsAdmin(_eva)) client = await RegisterAsync(eva, "ana@x.y");
        var changes = new UserClient { IdUser = client, Name = "Nueva", LastNamePaternal = "Paz", Email = "ana@x.y" };

        using (var eva = AsAdmin(_eva)) Assert.True(await new UserService(eva).UpdateClientAsync(changes, [])); // solo suyo
        using (var super = AsSuper()) await new UserService(super).UpdateClientAsync(changes, [_eva, _raul]);
        using (var eva = AsAdmin(_eva))
        {
            var service = new UserService(eva);
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateClientAsync(changes, []));
            await service.ChangeClientStateAsync(client, ClientState.NOT_AVAILABLE);
            await Assert.ThrowsAsync<InvalidOperationException>(() => RentAsync(eva, client, _db.AddProperty("De Eva", _eva)));
        }
        using (var raul = AsAdmin(_raul)) await RentAsync(raul, client, _db.AddProperty("De Raúl", _raul)); // el bloqueo de Eva no le afecta

        // Quien le renta no se puede quitar; Eva sí
        using (var super = AsSuper()) await new UserService(super).UpdateClientAsync(changes, []);
        using var all = _db.CreateContext();
        Assert.Equal(_raul, Assert.Single(all.ClientLinks.ToList()).IdAdmin);
    }

    [Fact]
    public async Task TransferMovesRentsAndTenants()
    {
        var property = _db.AddProperty("Casa", _eva);
        long client;
        using (var eva = AsAdmin(_eva))
        {
            client = await RegisterAsync(eva, "ana@x.y");
            await RentAsync(eva, client, property);
        }

        using (var super = AsSuper())
        {
            var changes = new Property { IdProperty = property, Name = "Casa", MonthlyPayment = 500, Description = "D", IdOwner = _raul };
            Assert.True(await new PropertyService(super).UpdatePropertyAsync(changes));
            changes.IdOwner = client; // no es administrador
            await Assert.ThrowsAsync<InvalidOperationException>(() => new PropertyService(super).UpdatePropertyAsync(changes));
        }

        using (var raul = AsAdmin(_raul))
        {
            Assert.Single(await new RentService(raul).GetActiveRentsAsync());
            Assert.Equal(client, Assert.Single(await new UserService(raul).GetClientsAsync()).IdUser);
        }
        using (var eva = AsAdmin(_eva))
        {
            Assert.Empty(await new RentService(eva).GetActiveRentsAsync());
            Assert.Empty(await new UserService(eva).GetClientsAsync());
        }

        // No puede quedar el mismo inquilino con dos rentas activas del mismo dueño
        var second = _db.AddProperty("Local", _eva);
        using var all = AsSuper();
        await RentAsync(all, client, second);
        await Assert.ThrowsAsync<InvalidOperationException>(() => new PropertyService(all).UpdatePropertyAsync(
            new Property { IdProperty = second, Name = "Local", MonthlyPayment = 500, Description = "D", IdOwner = _raul }));
    }

    private static async Task<long> AddBuildingAsync(ApplicationDBContext context, string name, long owner = 0)
    {
        var building = new Building { Name = name, IdOwner = owner };
        await new BuildingService(context).AddBuildingAsync(building);
        return building.IdBuilding;
    }

    private static async Task<long> AddApartmentAsync(ApplicationDBContext context, string name, long? building, PropertyType type = PropertyType.APARTMENT)
    {
        var property = new Property { Name = name, Description = "D", MonthlyPayment = 500, Type = type, IdBuilding = building };
        await new PropertyService(context).AddPropertyAsync(property);
        return property.IdProperty;
    }

    [Fact]
    public async Task ApartmentsAlwaysHaveABuildingOfTheSameOwner()
    {
        long foreign;
        using (var raul = AsAdmin(_raul)) foreign = await AddBuildingAsync(raul, "De Raúl", _eva); // aunque indique otro dueño, es suyo

        using var eva = AsAdmin(_eva);
        var building = await AddBuildingAsync(eva, "Casa Blanca");
        var first = await AddApartmentAsync(eva, "1", building);
        var second = await AddApartmentAsync(eva, "2", null);
        var third = await AddApartmentAsync(eva, "3", null);
        var house = await AddApartmentAsync(eva, "Casa", building, PropertyType.HOUSE);
        await Assert.ThrowsAsync<InvalidOperationException>(() => AddApartmentAsync(eva, "4", foreign));
        await Assert.ThrowsAsync<InvalidOperationException>(() => AddBuildingAsync(eva, " "));

        using var all = _db.CreateContext();
        string? BuildingOf(long id) => all.Properties.AsNoTracking().Include(p => p.Building).Single(p => p.IdProperty == id).Building?.Name;
        Assert.Equal(["Casa Blanca", "Sin edificio", "Sin edificio", null], new[] { first, second, third, house }.Select(BuildingOf));
        Assert.Equal(_raul, all.Buildings.Single(b => b.IdBuilding == foreign).IdOwner);
        Assert.Equal(3, all.Buildings.Count()); // "Sin edificio" se crea una sola vez

        // Moverlo a un edificio, y al editar sin indicar edificio, conservarlo
        using var again = AsAdmin(_eva);
        var service = new PropertyService(again);
        var changes = new Property { IdProperty = second, Name = "2", Description = "D", MonthlyPayment = 600, IdBuilding = building };
        Assert.True(await service.UpdatePropertyAsync(changes));
        changes.IdBuilding = null;
        Assert.True(await service.UpdatePropertyAsync(changes));
        Assert.Equal("Casa Blanca", BuildingOf(second));
        changes.IdBuilding = foreign;
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdatePropertyAsync(changes));
    }

    [Fact]
    public async Task BuildingsAreSeparatedByOwnerAndNotDeletedWithApartments()
    {
        long building, empty;
        using (var eva = AsAdmin(_eva))
        {
            building = await AddBuildingAsync(eva, "Casa Blanca");
            empty = await AddBuildingAsync(eva, "Vacío");
            await AddApartmentAsync(eva, "1", building);
        }

        using (var raul = AsAdmin(_raul))
        {
            var service = new BuildingService(raul);
            Assert.Empty(await service.GetAllBuildingsAsync());
            Assert.Null(await service.GetBuildingByIdAsync(building));
            Assert.False(await service.UpdateBuildingAsync(new Building { IdBuilding = building, Name = "X" }));
            Assert.False(await service.DeleteBuildingAsync(empty));
        }

        using var own = AsAdmin(_eva);
        var mine = new BuildingService(own);
        Assert.Single((await mine.GetBuildingByIdAsync(building))!.Apartments);
        Assert.False(await mine.DeleteBuildingAsync(building));
        Assert.True(await mine.DeleteBuildingAsync(empty));
    }

    [Fact]
    public async Task TransferringABuildingMovesItsApartmentsAndTenants()
    {
        long building, first, client;
        using (var eva = AsAdmin(_eva))
        {
            building = await AddBuildingAsync(eva, "Casa Blanca");
            first = await AddApartmentAsync(eva, "1", building);
            await AddApartmentAsync(eva, "2", building);
            client = await RegisterAsync(eva, "ana@x.y");
            await RentAsync(eva, client, first);
        }

        using (var super = AsSuper())
        {
            Assert.True(await new BuildingService(super).UpdateBuildingAsync(new Building { IdBuilding = building, Name = "Casa Blanca", IdOwner = _raul }));
        }

        using (var raul = AsAdmin(_raul))
        {
            Assert.Equal(2, Assert.Single(await new BuildingService(raul).GetAllBuildingsAsync()).Apartments.Count);
            Assert.Single(await new RentService(raul).GetActiveRentsAsync());
            Assert.Equal(client, Assert.Single(await new UserService(raul).GetClientsAsync()).IdUser);
        }
        using (var eva = AsAdmin(_eva))
        {
            Assert.Empty(await new BuildingService(eva).GetAllBuildingsAsync());
            Assert.Empty(await new PropertyService(eva).GetAllPropertiesAsync());
            Assert.Empty(await new UserService(eva).GetClientsAsync());
        }

        // Al pasar solo un departamento, sale del edificio y va al "Sin edificio" del nuevo dueño
        using (var super = AsSuper())
        {
            await new PropertyService(super).UpdatePropertyAsync(
                new Property { IdProperty = first, Name = "1", Description = "D", MonthlyPayment = 500, IdOwner = _eva });
        }
        using var all = _db.CreateContext();
        var moved = all.Properties.Include(p => p.Building).Single(p => p.IdProperty == first);
        Assert.Equal((_eva, _eva, "Sin edificio"), (moved.IdOwner, moved.Building!.IdOwner, moved.Building.Name));
    }
}
