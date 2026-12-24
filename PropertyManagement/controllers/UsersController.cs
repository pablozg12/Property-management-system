namespace PropertyManagement.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyManagement.services;
using PropertyManagement.models;
using PropertyManagement.ViewModels;

[Authorize(Roles = Roles.Admin)]
public class UsersController : Controller
{
    private readonly UserService _userService;

    // Inyectamos el UserService que ya creamos y registramos
    public UsersController(UserService userService)
    {
        _userService = userService;
    }

    // GET: /Clients/
    public async Task<IActionResult> ListUsers()
    {
        // Obtenemos todos los usuarios (o podrías filtrar solo clientes en tu servicio)
        var users = await _userService.getAllUsersAsync();

        // Mapeamos la entidad de base de datos al DTO/ViewModel
        var userViewModels = users.Select(u => new UserListItemViewModel
        {
            Id = u.IdUser,
            Name = u.name,
            Email = u.email,
            PhoneNum = u.phoneNum,
            Role = u is PropertyManagement.models.UserAdmin ? "Administrador" : "Cliente"
        }).ToList();

        return View(userViewModels); // Busca una vista en Views/Clients/Index.cshtml
    }

    // GET: /Clients/Create
    [HttpGet]
    public IActionResult Create()
    {
        return View(); // Muestra el formulario vacío
    }

    // POST: /Clients/Create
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
            name = model.Name,
            lastNamePaternal = model.LastNamePaternal,
            lastNameMaternal = model.LastNameMaternal,
            phoneNum = model.PhoneNum,
            email = model.Email,
            password = model.Password
        };

        try
        {
            // Usamos nuestro servicio para registrar aplicando las reglas de negocio
            await _userService.registerClientAsync(client);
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