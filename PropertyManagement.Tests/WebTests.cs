using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PropertyManagement.Data;
using PropertyManagement.Models;
using PropertyManagement.Services;

namespace PropertyManagement.Tests;

// Recorre la aplicación completa por HTTP, con SQLite en lugar de MySQL
public sealed class WebTests : IAsyncLifetime
{
    private const string Password = "clave-segura";

    private readonly TestDatabase _db = new();
    private readonly string _photosFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly string _idsFolder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly WebApplicationFactory<Program> _factory;

    public WebTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<ApplicationDBContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<ApplicationDBContext>>();
            services.AddDbContext<ApplicationDBContext>(options => options.UseSqlite(_db.ConnectionString));
            services.Remove(services.Single(s => s.ImplementationType == typeof(DebtRefreshService)));
            services.AddSingleton(new PhotoStorage(_photosFolder));
            services.AddSingleton(new IdDocumentStorage(_idsFolder, new EphemeralDataProtectionProvider()));
        }));
    }

    public async Task InitializeAsync()
    {
        using var context = _db.CreateContext();
        var service = new UserService(context);
        await service.RegisterAdminAsync(new UserAdmin { Name = "Admin", LastNamePaternal = "A", Email = "admin@x.y", Password = Password, IsSuperAdmin = true });
        await service.RegisterClientAsync(new UserClient { Name = "Ana", LastNamePaternal = "Paz", Email = "ana@x.y", Password = Password, IdFrontFile = "f.bin", IdBackFile = "b.bin" });
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        _db.Dispose();
        if (Directory.Exists(_photosFolder)) Directory.Delete(_photosFolder, recursive: true);
        if (Directory.Exists(_idsFolder)) Directory.Delete(_idsFolder, recursive: true);
    }

    // Abre la página para obtener el token antifalsificación y envía los campos
    private static async Task<HttpResponseMessage> SubmitAsync(HttpClient http, string page, string action, params (string Key, string Value)[] fields)
    {
        var html = await http.GetStringAsync(page);
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        var data = fields.Append(("__RequestVerificationToken", token)).Select(f => KeyValuePair.Create(f.Item1, f.Item2));

        return await http.PostAsync(action, new FormUrlEncodedContent(data));
    }

    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13];

    // Igual que SubmitAsync, pero con archivos
    private static async Task<HttpResponseMessage> UploadAsync(HttpClient http, string page, string action, (string, string)[] fields, params (string Key, byte[] Content)[] files)
    {
        var html = await http.GetStringAsync(page);
        var form = new MultipartFormDataContent { { new StringContent(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value), "__RequestVerificationToken" } };
        foreach (var (key, value) in fields) form.Add(new StringContent(value), key);
        foreach (var (key, content) in files) form.Add(new ByteArrayContent(content), key, "foto.png");
        return await http.PostAsync(action, form);
    }

    private static Task<HttpResponseMessage> CreateClientAsync(HttpClient http, (string, string)[] fields) =>
        UploadAsync(http, "/Users/Create", "/Users/Create", fields, ("IdFront", Png), ("IdBack", [.. Png, 1]));

    private async Task<HttpClient> LoginAsync(string email)
    {
        var http = _factory.CreateClient();
        var response = await SubmitAsync(http, "/Account/Login", "/Account/Login", ("Email", email), ("Password", Password));
        Assert.NotEqual("/Account/Login", PathOf(response));
        return http;
    }

    private static string PathOf(HttpResponseMessage response) => response.RequestMessage!.RequestUri!.AbsolutePath;

    private static async Task<string> TextOf(HttpResponseMessage response) => WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    private static (string, string)[] NewUser(string email, params (string, string)[] extra) =>
        [("Name", "Luis"), ("LastNamePaternal", "López"), ("LastNameMaternal", "Gil"), ("Email", email), ("Password", "password1"), .. extra];

    [Theory]
    [InlineData("/Users/ListUsers")]
    [InlineData("/Users/Create")]
    [InlineData("/Admins")]
    [InlineData("/Admins/Create")]
    [InlineData("/Properties")]
    [InlineData("/Rents")]
    public async Task ManagementPagesAreOnlyForAdmins(string page)
    {
        Assert.Equal("/Account/Login", PathOf(await _factory.CreateClient().GetAsync(page)));
        Assert.Equal("/Account/AccessDenied", PathOf(await (await LoginAsync("ana@x.y")).GetAsync(page)));

        var admin = await (await LoginAsync("admin@x.y")).GetAsync(page);
        Assert.Equal(HttpStatusCode.OK, admin.StatusCode);
        Assert.Equal(page, PathOf(admin));
    }

    [Theory]
    [InlineData("/Account/Login")]
    [InlineData("/Privacy")]
    [InlineData("/Error")]
    [InlineData("/css/site.css")]
    public async Task PublicPagesDoNotRequireLogin(string page)
    {
        var response = await _factory.CreateClient().GetAsync(page);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(page, PathOf(response));
    }

    [Theory]
    [InlineData("ana@x.y", "incorrecta")]
    [InlineData("nadie@x.y", Password)]
    public async Task WrongCredentialsShowTheSameError(string email, string password)
    {
        var http = _factory.CreateClient();
        var response = await SubmitAsync(http, "/Account/Login", "/Account/Login", ("Email", email), ("Password", password));

        Assert.Contains("Correo o contraseña incorrectos.", await TextOf(response));
        Assert.Equal("/Account/Login", PathOf(await http.GetAsync("/")));
    }

    [Fact]
    public async Task LoginDoesNotRedirectToOtherSites()
    {
        var http = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await SubmitAsync(http, "/Account/Login", "/Account/Login",
            ("Email", "ana@x.y"), ("Password", Password), ("ReturnUrl", "https://example.com/"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task LogoutEndsTheSession()
    {
        var http = await LoginAsync("ana@x.y");

        await SubmitAsync(http, "/", "/Account/Logout");

        Assert.Equal("/Account/Login", PathOf(await http.GetAsync("/")));
    }

    [Fact]
    public async Task AdminCreatesClientAndProtectedFieldsAreIgnored()
    {
        var http = await LoginAsync("admin@x.y");

        var response = await CreateClientAsync(http, NewUser("luis@x.y", ("Debt", "-999"), ("State", "1"), ("IdFrontFile", "otro.bin")));

        Assert.Equal("/Users/ListUsers", PathOf(response));
        Assert.Contains("Luis López Gil", await TextOf(response));

        using var context = _db.CreateContext();
        var client = context.Clients.Single(c => c.Email == "luis@x.y");
        Assert.Equal(0, client.Debt);
        Assert.Equal(ClientState.AVAILABLE, client.State);
        Assert.NotEqual("password1", client.Password);
        Assert.NotEqual("otro.bin", client.IdFrontFile);
    }

    [Fact]
    public async Task AdminCreatesAnotherAdminButNotWithARepeatedEmail()
    {
        var http = await LoginAsync("admin@x.y");

        Assert.Equal("/Admins", PathOf(await SubmitAsync(http, "/Admins/Create", "/Admins/Create", NewUser("otro@x.y"))));

        var repeated = await SubmitAsync(http, "/Admins/Create", "/Admins/Create", NewUser("ana@x.y"));
        Assert.Contains("El correo ya está registrado.", await TextOf(repeated));
        using var context = _db.CreateContext();
        Assert.Equal(2, context.Admins.Count());
    }

    // Registra un administrador sin permisos de superadmin
    private async Task<long> AddAdminAsync(string email = "gestor@x.y")
    {
        using var context = _db.CreateContext();
        return (await new UserService(context).RegisterAdminAsync(
            new UserAdmin { Name = "Eva", LastNamePaternal = "Ruiz", Email = email, Password = Password })).IdUser;
    }

    private static (string, string)[] AdminFields(long id, string super, string password = "") =>
        [("Form.Id", id.ToString()), ("Form.Name", "Eva"), ("Form.LastNamePaternal", "Ruiz"), ("Form.Email", "gestor@x.y"), ("Form.IsSuperAdmin", super), ("Form.NewPassword", password)];

    [Fact]
    public async Task AdminsManageTheBusinessButNotOtherAdminsNorDelete()
    {
        await AddAdminAsync();
        var http = await LoginAsync("gestor@x.y");
        foreach (var page in new[] { "/Users/ListUsers", "/Users/Create", "/Properties", "/Rents" })
        {
            Assert.Equal(page, PathOf(await http.GetAsync(page)));
        }
        var html = await http.GetStringAsync("/Users/ListUsers");
        Assert.DoesNotContain("href=\"/Admins\"", html);
        Assert.DoesNotContain("Eliminar", html);

        Assert.Equal("/Account/AccessDenied", PathOf(await http.GetAsync("/Admins")));
        var property = _db.AddProperty("Casa", _db.CreateContext().Admins.Single(a => !a.IsSuperAdmin).IdUser);
        Assert.DoesNotContain("deletePropertyForm", await http.GetStringAsync($"/Properties/Edit/{property}"));
        var client = _db.AddClient("libre@x.y");
        foreach (var (action, id) in new[] { ("/Users/Delete", client), ("/Properties/Delete", property), ("/Admins/ChangeAccess", client) })
        {
            Assert.Equal("/Account/AccessDenied", PathOf(await SubmitAsync(http, "/Users/ListUsers", action, ("id", id.ToString()))));
        }
        Assert.Equal("/Account/AccessDenied", PathOf(await SubmitAsync(http, "/Users/ListUsers", "/Admins/Create", NewUser("otro@x.y", ("IsSuperAdmin", "true")))));

        using var context = _db.CreateContext();
        Assert.True(context.Users.Any(u => u.IdUser == client));
        Assert.Single(context.Properties.ToList());
        Assert.Equal(2, context.Admins.Count());
    }

    [Fact]
    public async Task AdminsCannotOpenOtherBusinessesByUrl()
    {
        var id = await AddAdminAsync();
        var super = await LoginAsync("admin@x.y");
        await CreateClientAsync(super, NewUser("luis@x.y"));
        long client;
        using (var context = _db.CreateContext()) client = context.Clients.Single(c => c.Email == "luis@x.y").IdUser;
        var rent = new Rent { IdClient = client, IdProperty = _db.AddProperty("Ajena"), Amount = 500, StartDate = DateTime.Today, FinishDate = DateTime.Today.AddMonths(6) };
        using (var context = _db.CreateContext()) await new RentService(context).AddRentAsync(rent);
        var own = _db.AddProperty("Propia", id);

        var http = await LoginAsync("gestor@x.y");
        foreach (var url in new[] { $"/Rents/Details/{rent.IdRent}", $"/Rents/Settle/{rent.IdRent}", $"/Users/IdDocument/{client}?side=front" })
        {
            Assert.Equal(HttpStatusCode.OK, (await super.GetAsync(url)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync(url)).StatusCode);
        }
        Assert.DoesNotContain("Ajena", await http.GetStringAsync("/Rents"));
        var properties = await http.GetStringAsync("/Properties");
        Assert.DoesNotContain("Ajena", properties);
        Assert.Contains("Propia", properties);
        Assert.DoesNotContain("luis@x.y", await http.GetStringAsync("/Users/ListUsers"));
        await SubmitAsync(http, "/Rents", "/Rents/Cancel", ("id", rent.IdRent.ToString()));

        // Aunque se envíe otro dueño en el formulario, la propiedad sigue siendo suya
        await SubmitAsync(http, "/Properties", "/Properties/Save", ("Id", own.ToString()), ("Name", "Propia 2"), ("Type", "1"), ("Zone", "Centro"), ("Address", "Calle 5"),
            ("MonthlyPayment", "600"), ("Description", "D"), ("IdOwner", "1"));
        using var after = _db.CreateContext();
        Assert.Equal(RentState.ACTIVE, after.Rents.Single().State);
        Assert.Equal(("Propia 2", id), after.Properties.Where(p => p.IdProperty == own).AsEnumerable().Select(p => (p.Name, p.IdOwner)).Single());

        // Con el correo de un cliente ajeno recibe un aviso, sin sus datos
        Assert.Contains("pide al superadministrador", await TextOf(await CreateClientAsync(http, NewUser("luis@x.y"))));
    }

    [Fact]
    public async Task DeactivatedAdminsLoseAccessImmediately()
    {
        var id = await AddAdminAsync();
        var super = await LoginAsync("admin@x.y");
        var admin = await LoginAsync("gestor@x.y");

        await SubmitAsync(super, "/Admins", "/Admins/ChangeAccess", ("id", id.ToString()), ("active", "false"));

        Assert.Equal("/Account/Login", PathOf(await admin.GetAsync("/Rents")));
        var rejected = await SubmitAsync(_factory.CreateClient(), "/Account/Login", "/Account/Login", ("Email", "gestor@x.y"), ("Password", Password));
        Assert.Contains("Tu cuenta está desactivada.", await TextOf(rejected));

        await SubmitAsync(super, "/Admins", "/Admins/ChangeAccess", ("id", id.ToString()), ("active", "true"));
        await LoginAsync("gestor@x.y");
    }

    [Fact]
    public async Task ChangingTheRoleOrThePasswordEndsTheSession()
    {
        var id = await AddAdminAsync();
        var super = await LoginAsync("admin@x.y");

        var admin = await LoginAsync("gestor@x.y");
        Assert.Equal("/Admins", PathOf(await SubmitAsync(super, "/Admins", "/Admins/Edit", AdminFields(id, "true"))));
        Assert.Equal("/Account/Login", PathOf(await admin.GetAsync("/Rents")));
        admin = await LoginAsync("gestor@x.y");
        Assert.Equal("/Admins", PathOf(await admin.GetAsync("/Admins")));

        await SubmitAsync(super, "/Admins", "/Admins/Edit", AdminFields(id, "false", "otra-clave-1"));
        Assert.Equal("/Account/Login", PathOf(await admin.GetAsync("/Rents")));
        using var context = _db.CreateContext();
        Assert.NotNull(await new UserService(context).AuthenticateAsync("gestor@x.y", "otra-clave-1"));
    }

    [Fact]
    public async Task SuperAdminsCannotRemoveTheirOwnAccess()
    {
        var http = await LoginAsync("admin@x.y");
        long id;
        using (var context = _db.CreateContext()) id = context.Admins.Single().IdUser;

        var rejected = await SubmitAsync(http, "/Admins", "/Admins/ChangeAccess", ("id", id.ToString()), ("active", "false"));
        Assert.Contains("No puedes quitarte tu propio acceso.", await TextOf(rejected));
        await SubmitAsync(http, "/Admins", "/Admins/Edit",
            ("Form.Id", id.ToString()), ("Form.Name", "Nuevo"), ("Form.LastNamePaternal", "A"), ("Form.Email", "admin@x.y"), ("Form.IsSuperAdmin", "false"));

        using var after = _db.CreateContext();
        var admin = after.Admins.Single();
        Assert.Equal(("Nuevo", true, true), (admin.Name, admin.IsSuperAdmin, admin.IsActive));

        // Tampoco otra persona puede dejar el sistema sin superadministradores
        var service = new UserService(after);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SetAdminActiveAsync(id, false, currentUserId: 0));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateAdminAsync(new UserAdmin { IdUser = id, Name = "N", LastNamePaternal = "A", Email = "admin@x.y" }, null, currentUserId: 0));
    }

    [Fact]
    public async Task ClientsCanSignUpAndOnlyTheSuperAdminSeesThem()
    {
        await AddAdminAsync();
        var http = _factory.CreateClient();
        Task<HttpResponseMessage> SignUpAsync(string email, string confirm) => UploadAsync(http, "/Account/SignUp", "/Account/SignUp",
            NewUser(email, ("ConfirmPassword", confirm), ("PhoneNum", "6441234567"), ("Debt", "-999")), ("IdFront", Png), ("IdBack", Png));

        Assert.Contains("Las contraseñas no coinciden.", await TextOf(await SignUpAsync("luis@x.y", "otra-clave")));
        Assert.Contains("El correo ya está registrado.", await TextOf(await SignUpAsync("ana@x.y", "password1")));
        Assert.Empty(Directory.GetFiles(_idsFolder));

        Assert.Equal("/Catalog", PathOf(await SignUpAsync("luis@x.y", "password1")));
        Assert.Equal("/Account/Profile", PathOf(await http.GetAsync("/Account/Profile"))); // entra sin iniciar sesión otra vez
        Assert.Equal("/Account/AccessDenied", PathOf(await http.GetAsync("/Users/ListUsers")));

        Assert.Contains("luis@x.y", await (await LoginAsync("admin@x.y")).GetStringAsync("/Users/ListUsers"));
        Assert.DoesNotContain("luis@x.y", await (await LoginAsync("gestor@x.y")).GetStringAsync("/Users/ListUsers"));
    }

    [Fact]
    public async Task TooManyLoginAttemptsAreRejected()
    {
        var http = _factory.CreateClient();
        HttpResponseMessage response = null!;
        for (var i = 0; i < 11; i++)
        {
            response = await SubmitAsync(http, "/Account/Login", "/Account/Login", ("Email", "ana@x.y"), ("Password", "incorrecta"));
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
    }

    [Fact]
    public async Task SignUpWithAnOpenSessionCreatesNothing()
    {
        var http = await LoginAsync("admin@x.y");
        var html = await http.GetStringAsync("/Users/Create");
        var form = new MultipartFormDataContent { { new StringContent(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value), "__RequestVerificationToken" } };
        foreach (var (k, v) in NewUser("z@x.y", ("ConfirmPassword", "password1"), ("PhoneNum", "6441234567"))) form.Add(new StringContent(v), k);
        form.Add(new ByteArrayContent(Png), "IdFront", "a.png"); form.Add(new ByteArrayContent(Png), "IdBack", "a.png");
        await http.PostAsync("/Account/SignUp", form);
        using var context = _db.CreateContext();
        Assert.False(context.Clients.Any(c => c.Email == "z@x.y"));
        Assert.Equal("/Admins", PathOf(await http.GetAsync("/Admins"))); // conserva su sesión
    }

    [Fact]
    public async Task AdminsOpenOnlyTheirOwnBuildings()
    {
        var owner = await AddAdminAsync();
        long own, foreign;
        using (var context = _db.CreateContext())
        {
            var service = new BuildingService(context);
            var mine = new Building { Name = "Casa Blanca", IdOwner = owner };
            var other = new Building { Name = "Ajeno", IdOwner = context.Admins.Single(a => a.IsSuperAdmin).IdUser };
            await service.AddBuildingAsync(mine);
            await service.AddBuildingAsync(other);
            (own, foreign) = (mine.IdBuilding, other.IdBuilding);
            await new PropertyService(context).AddPropertyAsync(new Property
            {
                Name = "Departamento 1", Description = "D", MonthlyPayment = 4500, IdOwner = owner, IdBuilding = own
            });
        }

        var http = await LoginAsync("gestor@x.y");
        var list = WebUtility.HtmlDecode(await http.GetStringAsync("/Properties"));
        Assert.Contains("Casa Blanca", list);
        Assert.Contains("1 de 1 departamentos disponibles", list);
        Assert.DoesNotContain("Ajeno", list);

        var details = WebUtility.HtmlDecode(await http.GetStringAsync($"/Buildings/Details/{own}"));
        Assert.Contains("Departamento 1", details);
        Assert.Contains("$4,500.00", details);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/Buildings/Details/{foreign}")).StatusCode);
        Assert.Equal("/Account/AccessDenied", PathOf(await (await LoginAsync("ana@x.y")).GetAsync($"/Buildings/Details/{own}")));
    }

    [Fact]
    public async Task AdminsAddAndEditTheirOwnBuildings()
    {
        var owner = await AddAdminAsync();
        var http = await LoginAsync("gestor@x.y");
        (string, string)[] Fields(string name, string id = "", params (string, string)[] extra) =>
            [("Id", id), ("IsBuilding", id == "" ? "false" : "true"), ("Type", "0"), ("Name", name), ("Zone", "Centro"), ("Address", "Calle 5"),
             ("Description", "D"), ("IdOwner", "1"), .. extra]; // el dueño se ignora: no es superadmin
        static (string, string)[] Apartment(int i, string name, string payment, long? id = null) =>
            [($"Apartments[{i}].Id", id.ToString() ?? ""), ($"Apartments[{i}].Name", name), ($"Apartments[{i}].MonthlyPayment", payment), ($"Apartments[{i}].Description", "D")];
        Building Load()
        {
            using var context = _db.CreateContext();
            return context.Buildings.Include(b => b.Apartments).Single();
        }

        Assert.Contains("El nombre es obligatorio.", await TextOf(await UploadAsync(http, "/Properties/Create", "/Properties/Save", Fields(""))));
        Assert.Contains("El monto debe ser mayor que cero.", await TextOf(await UploadAsync(http, "/Properties/Create", "/Properties/Save", Fields("X", "", Apartment(0, "1", "0")))));

        // El edificio se registra junto con sus departamentos
        var added = await UploadAsync(http, "/Properties/Create", "/Properties/Save",
            Fields("Casa Blanca", "", [.. Apartment(0, "Departamento 1", "4000"), .. Apartment(1, "Departamento 2", "4500.50")]), ("Photos", Png));
        var building = Load();
        Assert.Equal($"/Buildings/Details/{building.IdBuilding}", PathOf(added));
        Assert.Equal(("Casa Blanca", "Centro", owner), (building.Name, building.Zone, building.IdOwner));
        Assert.Equal([("Departamento 1", 4000m), ("Departamento 2", 4500.50m)], building.Apartments.OrderBy(a => a.Name).Select(a => (a.Name, a.MonthlyPayment)));
        Assert.All(building.Apartments, a => Assert.Equal((owner, PropertyType.APARTMENT), (a.IdOwner, a.Type)));

        // En la lista general sale el edificio, no sus departamentos
        var list = await http.GetStringAsync("/Properties");
        Assert.Contains("Casa Blanca", list);
        Assert.DoesNotContain("Departamento 1", list);

        // Al editar se cambia uno, se agrega otro y el que no se envía se conserva
        var edit = $"/Properties/EditBuilding/{building.IdBuilding}";
        var id = building.IdBuilding.ToString();
        var first = building.Apartments.Single(a => a.Name == "Departamento 1").IdProperty;
        Assert.Contains("La foto debe ser JPG, PNG o WebP.", await TextOf(await UploadAsync(http, edit, "/Properties/Save", Fields("X", id), ("Photos", "no es una foto"u8.ToArray()))));
        Assert.Single(Directory.GetFiles(_photosFolder));
        await UploadAsync(http, edit, "/Properties/Save",
            Fields("Casa Azul", id, [("RemovedPhotos", building.PhotoPaths.Single()), .. Apartment(0, "Departamento 1A", "4100", first), .. Apartment(1, "Departamento 3", "5000")]));
        building = Load();
        Assert.Equal("Casa Azul", building.Name);
        Assert.Empty(building.PhotoPaths);
        Assert.Empty(Directory.GetFiles(_photosFolder));
        Assert.Equal(["Departamento 1A", "Departamento 2", "Departamento 3"], building.Apartments.Select(a => a.Name).Order());

        // No se puede editar un departamento de otro edificio desde este
        var foreign = _db.AddProperty("Ajena");
        Assert.Contains("ya no está en este edificio", await TextOf(await UploadAsync(http, edit, "/Properties/Save", Fields("Casa Azul", id, Apartment(0, "Robado", "1", foreign)))));

        // Otro administrador no lo puede abrir ni guardar
        await AddAdminAsync("otro@x.y");
        var other = await LoginAsync("otro@x.y");
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(edit)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/Properties/Edit/{first}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await UploadAsync(other, "/Properties/Create", "/Properties/Save", Fields("Robado", id))).StatusCode);
    }

    [Fact]
    public async Task ApartmentsAreManagedFromTheirBuilding()
    {
        long first, second, apartment;
        using (var context = _db.CreateContext())
        {
            var service = new BuildingService(context);
            var owner = context.Admins.Single().IdUser;
            var full = new Building { Name = "Uno", IdOwner = owner, Apartments = [new Property { Name = "Departamento 1", Description = "D", MonthlyPayment = 500 }] };
            var empty = new Building { Name = "Dos", IdOwner = owner };
            await service.AddBuildingAsync(full);
            await service.AddBuildingAsync(empty);
            (first, second, apartment) = (full.IdBuilding, empty.IdBuilding, full.Apartments.Single().IdProperty);
        }
        var http = await LoginAsync("admin@x.y");

        var changed = await SubmitAsync(http, $"/Buildings/Details/{first}", $"/Properties/ChangeState/{apartment}", ("available", "false"));
        Assert.Equal($"/Buildings/Details/{first}", PathOf(changed)); // vuelve al edificio
        Assert.Equal(PropertyState.NOT_AVAILABLE, _db.StateOf(apartment));

        // Moverlo a otro edificio; no se puede convertir en casa
        (string, string)[] Fields(string type) =>
            [("Id", apartment.ToString()), ("Type", type), ("Name", "Departamento 1"), ("Description", "D"), ("MonthlyPayment", "600"), ("IdBuilding", second.ToString()), ("Zone", "Z"), ("Address", "A")];
        Assert.Contains("no se puede convertir", await TextOf(await SubmitAsync(http, $"/Properties/Edit/{apartment}", "/Properties/Save", Fields("1"))));
        Assert.Equal($"/Buildings/Details/{second}", PathOf(await SubmitAsync(http, $"/Properties/Edit/{apartment}", "/Properties/Save", Fields("0"))));

        // Solo se elimina el edificio que quedó vacío
        await SubmitAsync(http, "/Properties", "/Properties/DeleteBuilding", ("id", first.ToString()));
        Assert.Contains("tiene departamentos", await TextOf(await SubmitAsync(http, "/Properties", "/Properties/DeleteBuilding", ("id", second.ToString()))));
        using var after = _db.CreateContext();
        Assert.Equal(second, after.Buildings.Single().IdBuilding);
        Assert.Equal((second, 600m), after.Properties.AsEnumerable().Select(p => (p.IdBuilding!.Value, p.MonthlyPayment)).Single());
    }

    [Fact]
    public async Task ApartmentsShowTheirBuildingInTheCatalogAndRents()
    {
        long rented;
        using (var context = _db.CreateContext())
        {
            var building = new Building
            {
                Name = "Casa Blanca", Zone = "Centro", Address = "Calle Secreta 5", IdOwner = context.Admins.Single().IdUser,
                Apartments = [new Property { Name = "Depa 1", Description = "D", MonthlyPayment = 500 }, new Property { Name = "Depa 2", Description = "D", MonthlyPayment = 500 }]
            };
            await new BuildingService(context).AddBuildingAsync(building);
            var rent = new Rent
            {
                IdClient = _db.AddClient("inquilino@x.y"), IdProperty = building.Apartments.First().IdProperty, Amount = 500,
                StartDate = DateTime.Today, FinishDate = DateTime.Today.AddMonths(6)
            };
            await new RentService(context).AddRentAsync(rent);
            rented = rent.IdRent;
        }

        var catalog = WebUtility.HtmlDecode(await (await LoginAsync("ana@x.y")).GetStringAsync("/Catalog"));
        Assert.Contains("Casa Blanca - Depa 2", catalog);
        Assert.Contains("en Centro", catalog);
        Assert.DoesNotContain("Calle Secreta 5", catalog); // la dirección completa no es pública

        var http = await LoginAsync("admin@x.y");
        foreach (var page in new[] { "/Rents", $"/Rents/Details/{rented}", "/Users/ListUsers" })
        {
            Assert.Contains("Casa Blanca - Depa 1", WebUtility.HtmlDecode(await http.GetStringAsync(page)));
        }
        Assert.Contains("Casa Blanca - Depa 2", WebUtility.HtmlDecode(await http.GetStringAsync("/Rents"))); // al registrar una renta
    }

    [Fact]
    public async Task ClientsOpenTheDetailOfAvailableProperties()
    {
        var property = _db.AddProperty("Casa Norte");
        var http = await LoginAsync("ana@x.y");
        var url = $"/Catalog/Details/{property}";

        Assert.Contains($"href=\"{url}\"", await http.GetStringAsync("/Catalog"));
        var detail = WebUtility.HtmlDecode(await http.GetStringAsync(url));
        Assert.Contains("Casa Norte", detail);
        Assert.Contains("$1,000.00", detail); // primer mes y depósito

        // Si ya no está disponible, no se puede abrir ni escribiendo la dirección
        using (var context = _db.CreateContext()) await new PropertyService(context).ChangePropertyStateAsync(property, PropertyState.NOT_AVAILABLE);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync(url)).StatusCode);
        Assert.Equal("/Account/Login", PathOf(await _factory.CreateClient().GetAsync(url)));
    }

    [Fact]
    public async Task PropertiesCanHaveADailyPrice()
    {
        var http = await LoginAsync("admin@x.y");
        (string, string)[] House(string daily, string id = "") =>
            [("Id", id), ("Type", "1"), ("Name", "Casa"), ("Description", "D"), ("Zone", "Z"), ("Address", "A"), ("MonthlyPayment", "4500"), ("DailyPayment", daily)];
        Property Load(string name)
        {
            using var context = _db.CreateContext();
            return context.Properties.Single(p => p.Name == name);
        }

        Assert.Contains("El monto debe ser mayor que cero.", await TextOf(await SubmitAsync(http, "/Properties/Create", "/Properties/Save", House("0"))));
        await SubmitAsync(http, "/Properties/Create", "/Properties/Save", House("300.50"));
        var house = Load("Casa");
        Assert.Equal(300.50m, house.DailyPayment);

        // Departamentos: uno con precio por día y otro sin él
        await SubmitAsync(http, "/Properties/Create", "/Properties/Save",
            ("Type", "0"), ("Name", "Edificio"), ("Description", "D"), ("Zone", "Z"), ("Address", "A"),
            ("Apartments[0].Name", "Depa 1"), ("Apartments[0].Description", "D"), ("Apartments[0].MonthlyPayment", "2000"), ("Apartments[0].DailyPayment", "150"),
            ("Apartments[1].Name", "Depa 2"), ("Apartments[1].Description", "D"), ("Apartments[1].MonthlyPayment", "2000"), ("Apartments[1].DailyPayment", ""));
        var apartment = Load("Depa 1");
        Assert.Equal((150m, null), (apartment.DailyPayment, Load("Depa 2").DailyPayment));

        // Al guardar el edificio se conserva
        await SubmitAsync(http, $"/Properties/EditBuilding/{apartment.IdBuilding}", "/Properties/Save",
            ("Id", apartment.IdBuilding.ToString()!), ("IsBuilding", "true"), ("Type", "0"), ("Name", "Edificio"), ("Description", "D"), ("Zone", "Z"), ("Address", "A"),
            ("Apartments[0].Id", apartment.IdProperty.ToString()), ("Apartments[0].Name", "Depa 1"), ("Apartments[0].Description", "D"), ("Apartments[0].MonthlyPayment", "2000"), ("Apartments[0].DailyPayment", "160"));
        Assert.Equal(160m, Load("Depa 1").DailyPayment);
        Assert.Contains("$160.00", await http.GetStringAsync($"/Buildings/Details/{apartment.IdBuilding}"));

        var client = await LoginAsync("ana@x.y");
        Assert.Contains("$300.50", await client.GetStringAsync("/Catalog"));
        Assert.Contains("$300.50", await client.GetStringAsync($"/Catalog/Details/{house.IdProperty}"));

        // Vacío: deja de rentarse por días
        await SubmitAsync(http, $"/Properties/Edit/{house.IdProperty}", "/Properties/Save", House("", house.IdProperty.ToString()));
        Assert.Null(Load("Casa").DailyPayment);
        Assert.DoesNotContain("al día", WebUtility.HtmlDecode(await client.GetStringAsync($"/Catalog/Details/{house.IdProperty}")));
    }

    [Fact]
    public async Task InvalidFormsShowErrorsAndSaveNothing()
    {
        var http = await LoginAsync("admin@x.y");

        var text = await TextOf(await SubmitAsync(http, "/Users/Create", "/Users/Create", ("Name", ""), ("Email", "noesemail"), ("Password", "123")));

        Assert.Contains("El nombre es obligatorio.", text);
        Assert.Contains("El correo no es válido.", text);
        Assert.Contains("Sube la foto del frente de la INE.", text);
        Assert.Contains("Sube la foto del reverso de la INE.", text);
        Assert.Contains("Debe tener entre 8 y 128 caracteres.", text);
        using var context = _db.CreateContext();
        Assert.Equal(2, context.Users.Count());
    }

    [Fact]
    public async Task ClientsOnlySeeAvailableProperties()
    {
        var owner = await AddAdminAsync();
        _db.AddProperty("Libre", owner);
        var hidden = _db.AddProperty("Oculta", owner);
        using (var context = _db.CreateContext())
        {
            await new PropertyService(context).ChangePropertyStateAsync(hidden, PropertyState.NOT_AVAILABLE);
        }

        var http = await LoginAsync("ana@x.y");
        var catalog = WebUtility.HtmlDecode(await http.GetStringAsync("/Catalog"));
        Assert.Contains("Libre", catalog);
        Assert.Contains("$500.00", catalog); // mensualidad
        Assert.DoesNotContain("Oculta", catalog);
        Assert.DoesNotContain("Eva Ruiz", catalog); // no muestra al dueño

        Assert.Equal("/Account/Login", PathOf(await _factory.CreateClient().GetAsync("/Catalog")));
        Assert.Equal("/Account/AccessDenied", PathOf(await (await LoginAsync("admin@x.y")).GetAsync("/Catalog")));

        // Al quitarle el acceso al dueño, sus propiedades dejan de ofrecerse
        using (var context = _db.CreateContext()) await new UserService(context).SetAdminActiveAsync(owner, false, 0);
        Assert.DoesNotContain("Libre", await http.GetStringAsync("/Catalog"));
    }

    [Fact]
    public async Task FormsWithoutAntiforgeryTokenAreRejected()
    {
        var http = await LoginAsync("admin@x.y");
        var data = NewUser("luis@x.y").Select(f => KeyValuePair.Create(f.Item1, f.Item2));

        var response = await http.PostAsync("/Users/Create", new FormUrlEncodedContent(data));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ClientIdIsEncryptedAndOnlyForAdmins()
    {
        var admin = await LoginAsync("admin@x.y");
        await CreateClientAsync(admin, NewUser("luis@x.y"));
        using var context = _db.CreateContext();
        var client = context.Clients.AsNoTracking().Single(c => c.Email == "luis@x.y");
        var url = $"/Users/IdDocument/{client.IdUser}?side=";

        var front = await admin.GetAsync(url + "front");
        Assert.Equal(Png, await front.Content.ReadAsByteArrayAsync());
        Assert.Equal("image/png", front.Content.Headers.ContentType!.MediaType);
        Assert.True(front.Headers.CacheControl!.NoStore);
        Assert.Equal([.. Png, 1], await admin.GetByteArrayAsync(url + "back"));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(url + "otro")).StatusCode);

        // En el disco no queda la imagen original
        Assert.All(Directory.GetFiles(_idsFolder), f => Assert.Equal(-1, File.ReadAllBytes(f).AsSpan().IndexOf(Png)));

        Assert.Equal("/Account/Login", PathOf(await _factory.CreateClient().GetAsync(url + "front")));
        Assert.Equal("/Account/AccessDenied", PathOf(await (await LoginAsync("ana@x.y")).GetAsync(url + "front")));

        // Al reemplazar o eliminar no quedan archivos viejos
        await UploadAsync(admin, "/Users/ListUsers", "/Users/Edit",
            [("Form.Id", client.IdUser.ToString()), ("Form.Name", "Luis"), ("Form.LastNamePaternal", "López"), ("Form.Email", "luis@x.y")], ("Form.IdFront", [.. Png, 2]));
        Assert.Equal([.. Png, 2], await admin.GetByteArrayAsync(url + "front"));
        Assert.Equal([.. Png, 1], await admin.GetByteArrayAsync(url + "back"));
        Assert.Equal(2, Directory.GetFiles(_idsFolder).Length);

        await SubmitAsync(admin, "/Users/ListUsers", "/Users/Delete", ("id", client.IdUser.ToString()));
        Assert.Empty(Directory.GetFiles(_idsFolder));
    }

    [Fact]
    public async Task RejectedClientsLeaveNoIdFiles()
    {
        var http = await LoginAsync("admin@x.y");

        var repeated = await CreateClientAsync(http, NewUser("ana@x.y"));
        Assert.Contains("El correo ya está registrado.", await TextOf(repeated));

        var fake = await UploadAsync(http, "/Users/Create", "/Users/Create", NewUser("luis@x.y"), ("IdFront", Png), ("IdBack", "<script>alert(1)</script>"u8.ToArray()));
        Assert.Contains("deben ser JPG, PNG o WebP", await TextOf(fake));

        Assert.Empty(Directory.GetFiles(_idsFolder));
        using var context = _db.CreateContext();
        Assert.Equal(1, context.Clients.Count());
    }

    [Fact]
    public async Task ClientListExcludesAdminsAndCanBeSearched()
    {
        var http = await LoginAsync("admin@x.y");
        await CreateClientAsync(http, NewUser("luis@x.y"));

        var all = WebUtility.HtmlDecode(await http.GetStringAsync("/Users/ListUsers"));
        Assert.Contains("Luis López Gil", all);
        Assert.Contains("Ana Paz", all);
        Assert.DoesNotContain("admin@x.y", all);

        var found = WebUtility.HtmlDecode(await http.GetStringAsync("/Users/ListUsers?search=lopez"));
        Assert.Contains("Luis López Gil", found);
        Assert.DoesNotContain("Ana Paz", found);
    }

    [Fact]
    public async Task AdminCanDisableAndDeleteClientsWithoutHistory()
    {
        var free = _db.AddClient("libre@x.y");
        var tenant = _db.AddClient("inquilino@x.y");
        using (var context = _db.CreateContext())
        {
            await new RentService(context).AddRentAsync(new Rent
            {
                IdClient = tenant, IdProperty = _db.AddProperty("Departamento E"), Amount = 500,
                StartDate = DateTime.Today, FinishDate = DateTime.Today.AddMonths(6)
            });
        }
        var http = await LoginAsync("admin@x.y");
        Assert.Contains("Departamento E", await http.GetStringAsync("/Users/ListUsers"));

        await SubmitAsync(http, "/Users/ListUsers", $"/Users/ChangeState/{free}", ("available", "false"));
        using (var context = _db.CreateContext())
        {
            Assert.Equal(ClientState.NOT_AVAILABLE, context.Clients.Single(c => c.IdUser == free).State);
        }

        var rejected = await SubmitAsync(http, "/Users/ListUsers", "/Users/Delete", ("id", tenant.ToString()));
        Assert.Contains("No se pudo eliminar", await TextOf(rejected));
        await SubmitAsync(http, "/Users/ListUsers", "/Users/Delete", ("id", free.ToString()));

        using var after = _db.CreateContext();
        Assert.False(after.Users.Any(u => u.IdUser == free));
        Assert.True(after.Users.Any(u => u.IdUser == tenant));
    }

    [Fact]
    public async Task AdminCanEditClientsButNotWithARepeatedEmail()
    {
        var client = _db.AddClient("libre@x.y");
        var http = await LoginAsync("admin@x.y");
        (string, string)[] Fields(string email, string id) =>
            [("Form.Id", id), ("Form.Name", "Eva"), ("Form.LastNamePaternal", "Ruiz"), ("Form.PhoneNum", "6441111111"), ("Form.Email", email), ("Form.Debt", "-999")];

        var repeated = await SubmitAsync(http, "/Users/ListUsers", "/Users/Edit", Fields("admin@x.y", client.ToString()));
        Assert.Contains("El correo ya está registrado.", await TextOf(repeated));

        using var context = _db.CreateContext();
        var password = context.Clients.AsNoTracking().Single(c => c.IdUser == client).Password;
        await SubmitAsync(http, "/Users/ListUsers", "/Users/Edit", Fields("eva@x.y", client.ToString()));
        var saved = context.Clients.Single(c => c.IdUser == client);
        Assert.Equal(("Eva", "Ruiz", "eva@x.y", "6441111111", 0m, password), (saved.Name, saved.LastNamePaternal, saved.Email, saved.PhoneNum, saved.Debt, saved.Password));

        // Los administradores no se pueden editar desde aquí
        var admin = context.Admins.Single().IdUser;
        Assert.Equal(HttpStatusCode.NotFound, (await SubmitAsync(http, "/Users/ListUsers", "/Users/Edit", Fields("z@x.y", admin.ToString()))).StatusCode);
    }

    [Fact]
    public async Task AdminCanDeletePropertiesWithoutHistory()
    {
        var free = _db.AddProperty("Libre");
        var rented = _db.AddProperty("Rentada");
        using (var context = _db.CreateContext())
        {
            await new RentService(context).AddRentAsync(new Rent
            {
                IdClient = _db.AddClient("inquilino@x.y"), IdProperty = rented, Amount = 500,
                StartDate = DateTime.Today, FinishDate = DateTime.Today.AddMonths(6)
            });
        }
        var http = await LoginAsync("admin@x.y");

        await SubmitAsync(http, "/Properties", "/Properties/Delete", ("id", free.ToString()));
        var rejected = await SubmitAsync(http, "/Properties", "/Properties/Delete", ("id", rented.ToString()));

        Assert.Contains("No se pudo eliminar", await TextOf(rejected));
        using var after = _db.CreateContext();
        Assert.Equal(rented, Assert.Single(after.Properties.ToList()).IdProperty);
    }

    [Fact]
    public async Task PropertiesCanHaveSeveralPhotos()
    {
        var http = await LoginAsync("admin@x.y");
        var id = _db.AddProperty();
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13];

        async Task<List<string>> SaveAsync(int newPhotos, params string[] removed)
        {
            var html = await http.GetStringAsync("/Properties");
            var form = new MultipartFormDataContent
            {
                { new StringContent(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value), "__RequestVerificationToken" },
                { new StringContent(id.ToString()), "Id" },
                { new StringContent("Casa"), "Name" },
                { new StringContent("1"), "Type" },
                { new StringContent("500"), "MonthlyPayment" },
                { new StringContent("Centro"), "Description" },
                { new StringContent("Centro"), "Zone" },
                { new StringContent("Calle 5"), "Address" }
            };
            foreach (var path in removed) form.Add(new StringContent(path), "RemovedPhotos");
            for (var i = 0; i < newPhotos; i++) form.Add(new ByteArrayContent(png), "Photos", "foto.png");
            (await http.PostAsync("/Properties/Save", form)).EnsureSuccessStatusCode();

            using var context = _db.CreateContext();
            return context.Properties.Single().PhotoPaths.ToList();
        }

        var photos = await SaveAsync(2);
        Assert.Equal(2, photos.Count);

        var changed = await SaveAsync(1, photos[0], "/uploads/de-otra-propiedad.png");
        Assert.Equal(2, changed.Count);
        Assert.Equal(photos[1], changed[0]);

        Assert.Equal(changed, await SaveAsync(5)); // supera el límite de 6: no guarda nada
        Assert.Equal(2, Directory.GetFiles(_photosFolder).Length);
    }

    [Fact]
    public async Task AdminCanAddAndEditProperties()
    {
        var http = await LoginAsync("admin@x.y");
        (string, string)[] Fields(string name, string payment, string id = "") =>
            [("Id", id), ("Name", name), ("Type", "1"), ("MonthlyPayment", payment), ("Description", "Con jardín"), ("Zone", "Centro"), ("Address", "Calle 5")];

        var invalid = await SubmitAsync(http, "/Properties", "/Properties/Save", Fields("Casa E", "0"));
        Assert.Contains("El monto debe ser mayor que cero.", await TextOf(invalid));

        await SubmitAsync(http, "/Properties", "/Properties/Save", Fields("Casa E", "2500"));
        using var context = _db.CreateContext();
        var property = Assert.Single(context.Properties.AsNoTracking().ToList());
        Assert.Equal(("Casa E", PropertyType.HOUSE, 2500m), (property.Name, property.Type, property.MonthlyPayment));

        await SubmitAsync(http, "/Properties", "/Properties/Save", Fields("Casa F", "3000", property.IdProperty.ToString()));
        property = Assert.Single(context.Properties.AsNoTracking().ToList());
        Assert.Equal(("Casa F", 3000m), (property.Name, property.MonthlyPayment));

        var missing = await SubmitAsync(http, "/Properties", "/Properties/Save", Fields("Casa G", "3000", "999"));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task AdminCanRegisterEditAndCancelRents()
    {
        var client = _db.AddClient("inquilino@x.y");
        var property = _db.AddProperty("Departamento E");
        var http = await LoginAsync("admin@x.y");
        static string Date(DateTime date) => date.ToString("yyyy-MM-dd");
        (string, string)[] Fields(DateTime finish) =>
            [("Form.IdProperty", property.ToString()), ("Form.IdClient", client.ToString()),
             ("Form.StartDate", Date(DateTime.Today)), ("Form.FinishDate", Date(finish)), ("Form.MinimumMonths", "6"), ("Form.Amount", "1")];

        Assert.Contains("Elige una propiedad.", await TextOf(await SubmitAsync(http, "/Rents", "/Rents/Save", ("Form.FinishDate", "2030-01-01"))));
        Assert.Contains("al menos 6 meses", await TextOf(await SubmitAsync(http, "/Rents", "/Rents/Save", Fields(DateTime.Today.AddMonths(5)))));

        var added = await SubmitAsync(http, "/Rents", "/Rents/Save", Fields(DateTime.Today.AddMonths(6)));
        Assert.Contains("$1,000.00", await TextOf(added)); // resumen: primer mes y depósito
        Assert.Contains("<td>Pagado</td>", await http.GetStringAsync("/Rents"));
        using var context = _db.CreateContext();
        var rent = Assert.Single(context.Rents.AsNoTracking().ToList());
        Assert.Equal((500m, 500m, client), (rent.Amount, rent.Deposit, rent.IdClient)); // el importe es el de la propiedad

        await SubmitAsync(http, "/Rents", "/Rents/Save", ("Form.Id", rent.IdRent.ToString()), ("Form.FinishDate", Date(DateTime.Today.AddMonths(9))));
        rent = context.Rents.AsNoTracking().Single();
        Assert.Equal((DateTime.Today, DateTime.Today.AddMonths(9), client), (rent.StartDate, rent.FinishDate, rent.IdClient));

        var cancelled = await SubmitAsync(http, "/Rents", "/Rents/Cancel", ("id", rent.IdRent.ToString()));
        Assert.Contains("el depósito no se devuelve.", await TextOf(cancelled));
        Assert.Equal(PropertyState.AVAILABLE, _db.StateOf(property));
    }

    [Fact]
    public async Task CancellingAfterTheMinimumPeriodAsksForTheDeductions()
    {
        var property = _db.AddProperty();
        var rent = new Rent
        {
            IdClient = _db.AddClient("inquilino@x.y"), IdProperty = property, Amount = 500, MinimumMonths = 1,
            StartDate = DateTime.Today, FinishDate = DateTime.Today.AddMonths(6)
        };
        using (var context = _db.CreateContext())
        {
            await new RentService(context).AddRentAsync(rent);
        }
        await _db.MoveRentAsync(rent.IdRent, DateTime.Today.AddMonths(-1), DateTime.Today.AddMonths(6));
        var http = await LoginAsync("admin@x.y");
        var page = $"/Rents/Settle/{rent.IdRent}";

        Assert.Equal(page, PathOf(await SubmitAsync(http, "/Rents", "/Rents/Cancel", ("id", rent.IdRent.ToString()))));
        Assert.Equal(PropertyState.NOT_AVAILABLE, _db.StateOf(property)); // hasta enviar el formulario no se cancela

        Assert.Contains("Escribe el importe de los daños.", await TextOf(await SubmitAsync(http, page, page, ("Form.DamageDetails", "Puerta rota"))));
        var settled = await TextOf(await SubmitAsync(http, page, page, ("Form.Damage", "120.50"), ("Form.DamageDetails", "Puerta rota"), ("Form.Water", "80")));

        Assert.Contains("Puerta rota", settled);
        Assert.Contains("$299.50", settled);
        Assert.Equal(PropertyState.AVAILABLE, _db.StateOf(property));
        Assert.Contains("ya está liquidado", await TextOf(await SubmitAsync(http, "/Rents", page, ("Form.Water", "10"))));
    }

    [Fact]
    public async Task RentsShowAsUnpaidUntilTheClientPays()
    {
        long rent;
        using (var context = _db.CreateContext())
        {
            var registered = new Rent
            {
                IdClient = _db.AddClient("inquilino@x.y"), IdProperty = _db.AddProperty(), Amount = 500,
                StartDate = DateTime.Today, FinishDate = DateTime.Today.AddMonths(6)
            };
            await new RentService(context).AddRentAsync(registered);
            rent = registered.IdRent;
        }
        await _db.MoveRentAsync(rent, DateTime.Today.AddMonths(-1), DateTime.Today.AddMonths(6));
        var http = await LoginAsync("admin@x.y");
        Assert.Contains("<td>Sin pagar</td>", await http.GetStringAsync("/Rents"));

        using (var context = _db.CreateContext())
        {
            await new PaymentService(context).AddPaymentAsync(new Payment { IdRent = rent, Amount = 500 });
        }
        Assert.Contains("<td>Pagado</td>", await http.GetStringAsync("/Rents"));
    }

    [Fact]
    public async Task AdminCanChangePropertyAvailability()
    {
        var property = _db.AddProperty();
        var http = await LoginAsync("admin@x.y");

        await SubmitAsync(http, "/Properties", $"/Properties/ChangeState/{property}", ("available", "false"));
        Assert.Equal(PropertyState.NOT_AVAILABLE, _db.StateOf(property));

        await SubmitAsync(http, "/Properties", $"/Properties/ChangeState/{property}", ("available", "true"));
        Assert.Equal(PropertyState.AVAILABLE, _db.StateOf(property));
    }
}
