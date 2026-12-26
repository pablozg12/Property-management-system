namespace PropertyManagement.Controllers;

using System.Globalization;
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

    // GET: /Users/ListUsers?search=ana. Solo clientes: los administradores están en /Admins
    public async Task<IActionResult> ListUsers(string? search)
    {
        search = search?.Trim();
        return View(new ClientListViewModel { Clients = await GetRowsAsync(search), Search = search });
    }

    private async Task<List<ClientRowViewModel>> GetRowsAsync(string? search = null)
    {
        var clients = await _userService.GetClientsAsync();

        var rows = clients.Select(c =>
        {
            var activeRent = c.Rents.FirstOrDefault(r => r.State == RentState.ACTIVE);
            return new ClientRowViewModel
            {
                Id = c.IdUser,
                Name = c.Name,
                LastNamePaternal = c.LastNamePaternal,
                LastNameMaternal = c.LastNameMaternal,
                Email = c.Email,
                PhoneNum = c.PhoneNum,
                Debt = c.Debt,
                RentedProperty = activeRent?.Property.Name,
                IsAvailable = c.State == ClientState.AVAILABLE && activeRent == null,
                HasHistory = c.Rents.Count > 0
            };
        });

        if (!string.IsNullOrEmpty(search))
        {
            rows = rows.Where(r => Matches(r.FullName, search) || Matches(r.Email, search) || Matches(r.PhoneNum, search));
        }

        return rows.OrderBy(r => r.FullName).ToList();
    }

    // Busca sin distinguir mayúsculas ni acentos
    private static bool Matches(string? text, string search)
    {
        return text != null && CultureInfo.InvariantCulture.CompareInfo.IndexOf(text, search, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
    }

    // POST: /Users/Edit
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit([Bind(Prefix = "Form")] EditClientViewModel form, string? search)
    {
        if (ModelState.IsValid)
        {
            try
            {
                var saved = await _userService.UpdateClientAsync(new UserClient
                {
                    IdUser = form.Id,
                    Name = form.Name,
                    LastNamePaternal = form.LastNamePaternal,
                    LastNameMaternal = form.LastNameMaternal,
                    PhoneNum = form.PhoneNum,
                    Email = form.Email
                });

                return saved ? RedirectToAction(nameof(ListUsers), new { search }) : NotFound();
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("", ex.Message);
            }
        }

        return View(nameof(ListUsers), new ClientListViewModel { Clients = await GetRowsAsync(), Form = form, ShowForm = true });
    }

    // POST: /Users/ChangeState/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeState(long id, bool available, string? search)
    {
        var state = available ? ClientState.AVAILABLE : ClientState.NOT_AVAILABLE;
        if (!await _userService.ChangeClientStateAsync(id, state))
        {
            TempData["Error"] = "El cliente ya no existe.";
        }

        return RedirectToAction(nameof(ListUsers), new { search });
    }

    // POST: /Users/Delete
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(long id)
    {
        if (!await _userService.DeleteClientAsync(id))
        {
            TempData["Error"] = "No se pudo eliminar: el cliente no existe o tiene rentas registradas.";
        }

        return RedirectToAction(nameof(ListUsers));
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