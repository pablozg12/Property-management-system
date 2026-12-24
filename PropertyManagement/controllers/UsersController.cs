namespace PropertyManagement.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyManagement.Services;
using PropertyManagement.Models;
using PropertyManagement.ViewModels;

[Authorize(Roles = Roles.Admin)]
public class UsersController : Controller
{
    private readonly UserService _userService;

    public UsersController(UserService userService)
    {
        _userService = userService;
    }

    // GET: /Users/ListUsers
    public async Task<IActionResult> ListUsers()
    {
        // Todos los usuarios: administradores y clientes
        var users = await _userService.GetAllUsersAsync();

        // Mapeamos la entidad de base de datos al DTO/ViewModel
        var userViewModels = users.Select(u => new UserListItemViewModel
        {
            Id = u.IdUser,
            Name = u.Name,
            LastNamePaternal = u.LastNamePaternal,
            LastNameMaternal = u.LastNameMaternal,
            Email = u.Email,
            PhoneNum = u.PhoneNum,
            Role = u is UserAdmin ? "Administrador" : "Cliente"
        }).ToList();

        return View(userViewModels);
    }

    // GET: /Users/Create
    [HttpGet]
    public IActionResult Create()
    {
        return View(); // Muestra el formulario vacío
    }

    // POST: /Users/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RegisterUserViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var client = new UserClient
        {
            Name = model.Name,
            LastNamePaternal = model.LastNamePaternal,
            LastNameMaternal = model.LastNameMaternal,
            PhoneNum = model.PhoneNum,
            Email = model.Email,
            Password = model.Password
        };

        try
        {
            // Usamos nuestro servicio para registrar aplicando las reglas de negocio
            await _userService.RegisterClientAsync(client);
            return RedirectToAction(nameof(ListUsers));
        }
        catch (InvalidOperationException ex)
        {
            // Si hay un error de negocio (ej. email duplicado), lo mostramos en la vista
            ModelState.AddModelError("", ex.Message);
            return View(model);
        }
    }
}