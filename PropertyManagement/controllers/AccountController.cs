using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyManagement.Models;
using PropertyManagement.Services;
using PropertyManagement.ViewModels;
using Microsoft.AspNetCore.RateLimiting;

namespace PropertyManagement.Controllers;

public class AccountController : Controller
{
    private readonly UserService _userService;
    private readonly IdDocumentStorage _idDocumentStorage;

    public AccountController(UserService userService, IdDocumentStorage idDocumentStorage)
    {
        _userService = userService;
        _idDocumentStorage = idDocumentStorage;
    }

    // GET: /Account/Login
    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    // GET: /Account/Profile
    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var id = long.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var user = await _userService.GetUserByIdAsync(id);
        if (user == null)
        {
            // La cuenta se eliminó con la sesión abierta
            await HttpContext.SignOutAsync();
            return RedirectToAction(nameof(Login));
        }

        return View(new UserListItemViewModel
        {
            Id = user.IdUser,
            Name = user.Name,
            LastNamePaternal = user.LastNamePaternal,
            LastNameMaternal = user.LastNameMaternal,
            Email = user.Email,
            PhoneNum = user.PhoneNum,
            Role = user switch
            {
                UserAdmin { IsSuperAdmin: true } => "Superadministrador",
                UserAdmin => "Administrador",
                _ => "Cliente"
            }
        });
    }

    // POST: /Account/Login
    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("account")]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userService.AuthenticateAsync(model.Email, model.Password);
        if (user == null)
        {
            // Mismo mensaje en ambos casos para no revelar qué correos existen
            ModelState.AddModelError("", "Correo o contraseña incorrectos.");
            return View(model);
        }

        if (user is UserAdmin { IsActive: false })
        {
            // Solo lo ve quien escribió bien la contraseña
            ModelState.AddModelError("", "Tu cuenta está desactivada. Habla con un superadministrador.");
            return View(model);
        }

        await HttpContext.SignInAsync(UserSession.CreatePrincipal(user));

        // Solo se permiten direcciones internas
        return Url.IsLocalUrl(model.ReturnUrl) ? LocalRedirect(model.ReturnUrl) : LocalRedirect("~/");
    }

    // POST: /Account/Logout
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    // GET: /Account/AccessDenied
    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied()
    {
        return View();
    }

    //GET: /Account/SignUp
    [HttpGet]
    [AllowAnonymous]
    public IActionResult SignUp(){
        // Con una sesión abierta no tiene sentido crear otra cuenta
        return User.Identity?.IsAuthenticated == true ? LocalRedirect("~/") : View();
    }

    //POST: /Account/SignUp
    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(25_000_000)] // dos fotos de 10 MB y el resto del formulario
    [EnableRateLimiting("account")]
    public async Task<IActionResult> SignUp(SignUpViewModel model){
        if(User.Identity?.IsAuthenticated == true){
            return LocalRedirect("~/");
        }else{
            return View(model);
        }

        if (!ModelState.IsValid){
            return View(model);
        }

        var client = new UserClient{
            Name = model.Name,
            LastNamePaternal = model.LastNamePaternal,
            LastNameMaternal = model.LastNameMaternal,
            PhoneNum = model.PhoneNum,
            Email = model.Email,
            Password = model.Password
        };

        try{
            // Usamos nuestro servicio para registrar aplicando las reglas de negocio
            await _idDocumentStorage.SaveWithAsync(model.IdFront, model.IdBack, (front, back) => {
                (client.IdFrontFile, client.IdBackFile) = (front, back);
                return _userService.RegisterClientAsync(client);});

        }catch(InvalidOperationException ex){
            // Si hay un error de negocio (ej. email duplicado), lo mostramos en la vista
            ModelState.AddModelError("", ex.Message);
            return View(model);
        }

        //Ya está registrado: entra a su cuenta
        await HttpContext.SignInAsync(UserSession.CreatePrincipal(client));
        return LocalRedirect("~/");
    }
}
