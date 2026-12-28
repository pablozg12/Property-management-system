using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyManagement.Models;
using PropertyManagement.Services;
using PropertyManagement.ViewModels;

namespace PropertyManagement.Controllers;

public class AccountController : Controller
{
    private readonly UserService _userService;

    public AccountController(UserService userService)
    {
        _userService = userService;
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
}
