using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using PropertyManagement.Data;
using PropertyManagement.Services;
using DotNetEnv;

var builder = WebApplication.CreateBuilder(args);

Env.Load();

var dbServer = Environment.GetEnvironmentVariable("DB_SERVER");
var dbName = Environment.GetEnvironmentVariable("DB_NAME");
var dbUser = Environment.GetEnvironmentVariable("DB_USER");
var dbPass = Environment.GetEnvironmentVariable("DB_PASSWORD");

// DB_PORT es opcional: si está vacío se usa el 3306
var dbPort = Environment.GetEnvironmentVariable("DB_PORT");
uint port = 3306;
if (!string.IsNullOrWhiteSpace(dbPort) && !uint.TryParse(dbPort, out port))
{
    throw new InvalidOperationException("DB_PORT debe ser un número, por ejemplo 3306.");
}

var connectionString = $"Server={dbServer};Port={port};Database={dbName};Uid={dbUser};Pwd={dbPass};";

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<AccessScope>();
builder.Services.AddDbContext<ApplicationDBContext>(options => options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)));

// Servicios de la aplicación
builder.Services.AddRazorPages();
builder.Services.AddControllersWithViews();

builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<PropertyService>();
builder.Services.AddScoped<BuildingService>();
builder.Services.AddScoped<RentService>();
var uploadsFolder = Path.Combine(builder.Environment.ContentRootPath, "uploads");
builder.Services.AddSingleton(new PhotoStorage(uploadsFolder));

// Nombre fijo: así las INE se pueden descifrar aunque el proyecto cambie de carpeta
builder.Services.AddDataProtection().SetApplicationName("PropertyManagement");
var idDocumentsFolder = Path.Combine(builder.Environment.ContentRootPath, "id-documents");
builder.Services.AddSingleton(services => new IdDocumentStorage(idDocumentsFolder, services.GetRequiredService<IDataProtectionProvider>()));
builder.Services.AddScoped<PaymentService>();
builder.Services.AddHostedService<DebtRefreshService>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.Events.OnValidatePrincipal = UserSession.ValidateAsync;
        if (!builder.Environment.IsDevelopment())
        {
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        }
    });

// Todo requiere iniciar sesión, salvo lo marcado con [AllowAnonymous]
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

//Máximo 10 intentos por minuto desde la misma dirección al iniciar sesión o crear una cuenta
builder.Services.AddRateLimiter(options => {
    options.AddPolicy("account",context => RateLimitPartition.GetFixedWindowLimiter(
    context.Connection.RemoteIpAddress?.ToString()??"",
    _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1)
    }));
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
        await context.HttpContext.Response.WriteAsync("Demasiados intentos. Espera un minuto y vuelve a intentarlo.",cancellationToken);
    };
});

var app = builder.Build();

await AccountInitializer.InitializeAsync(app.Services);

// Procesamiento de las peticiones HTTP
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // HSTS dura 30 días por defecto. Más información: https://aka.ms/aspnetcore-hsts
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

// Fotos subidas. Van después de UseAuthorization para que también requieran iniciar sesión
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsFolder),
    RequestPath = "/uploads"
});

app.MapControllerRoute(name: "default",pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapStaticAssets().AllowAnonymous();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();