namespace PropertyManagement.Controllers;

using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyManagement.Services;
using PropertyManagement.Models;
using PropertyManagement.ViewModels;

[Authorize(Roles = Roles.Admin)]
public class UsersController : Controller
{
    // Dos fotos de 10 MB y el resto del formulario
    private const int MaxRequestBytes = 25_000_000;

    private readonly UserService _userService;
    private readonly IdDocumentStorage _idDocuments;
    private readonly ILogger<UsersController> _logger;

    public UsersController(UserService userService, IdDocumentStorage idDocuments, ILogger<UsersController> logger)
    {
        _userService = userService;
        _idDocuments = idDocuments;
        _logger = logger;
    }

    // GET: /Users/ListUsers?search=ana. Solo clientes: los administradores están en /Admins
    public async Task<IActionResult> ListUsers(string? search)
    {
        search = search?.Trim();
        return View(await GetListAsync(search));
    }

    private bool IsSuperAdmin => User.IsInRole(Roles.SuperAdmin);

    private async Task<ClientListViewModel> GetListAsync(string? search = null)
    {
        var list = new ClientListViewModel { Clients = await GetRowsAsync(search), Search = search };
        if (IsSuperAdmin)
        {
            list.Admins = (await _userService.GetAdminsAsync()).Select(a => new OwnerOption(a.IdUser, a.FullName)).ToList();
        }
        return list;
    }

    private async Task<List<ClientRowViewModel>> GetRowsAsync(string? search)
    {
        var clients = await _userService.GetClientsAsync();
        var debts = await _userService.GetDebtsAsync(clients);
        var shared = IsSuperAdmin ? [] : await _userService.GetSharedClientIdsAsync();

        var rows = clients.Select(c =>
        {
            var rented = c.Rents.Where(r => r.State == RentState.ACTIVE).Select(r => r.Property.Name).ToList();
            var blocked = !IsSuperAdmin && c.Links.Any(l => l.IsBlocked);
            return new ClientRowViewModel
            {
                Id = c.IdUser,
                Name = c.Name,
                LastNamePaternal = c.LastNamePaternal,
                LastNameMaternal = c.LastNameMaternal,
                Email = c.Email,
                PhoneNum = c.PhoneNum,
                Debt = debts[c.IdUser],
                HasIdFront = c.IdFrontFile != null,
                HasIdBack = c.IdBackFile != null,
                IsReadOnly = shared.Contains(c.IdUser),
                AdminIds = c.Links.Select(l => l.IdAdmin).ToList(),
                RequiredAdminIds = c.Rents.Select(r => r.Property.IdOwner).Distinct().ToList(),
                IsLocked = !IsSuperAdmin && c.State != ClientState.AVAILABLE,
                RentedProperty = rented.Count == 0 ? null : string.Join(", ", rented),
                IsAvailable = c.State == ClientState.AVAILABLE && !blocked && rented.Count == 0,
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

    // GET: /Users/IdDocument/5?side=front. Única forma de ver una INE: descifra la foto y registra quién la abrió
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> IdDocument(long id, string side)
    {
        var client = await _userService.GetUserByIdAsync(id) as UserClient;
        var name = side switch
        {
            "front" => client?.IdFrontFile,
            "back" => client?.IdBackFile,
            _ => null
        };
        if (name == null)
        {
            return NotFound();
        }

        var document = await _idDocuments.ReadAsync(name);
        if (document == null)
        {
            _logger.LogError("No se pudo leer la INE del cliente {ClientId}: falta el archivo o la clave de cifrado.", id);
            return NotFound();
        }

        _logger.LogInformation("El administrador {AdminId} consultó la INE del cliente {ClientId}.", User.FindFirstValue(ClaimTypes.NameIdentifier), id);
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(document.Value.Content, document.Value.ContentType);
    }

    // Guarda las fotos elegidas y ejecuta la operación. Si algo falla, no deja archivos sueltos
    private async Task<T> WithIdDocumentsAsync<T>(IFormFile? front, IFormFile? back, Func<string?, string?, Task<T>> action)
    {
        string? frontName = null, backName = null;
        try
        {
            frontName = front == null ? null : await _idDocuments.SaveAsync(front);
            backName = back == null ? null : await _idDocuments.SaveAsync(back);
            return await action(frontName, backName);
        }
        catch
        {
            _idDocuments.Delete(frontName);
            _idDocuments.Delete(backName);
            throw;
        }
    }

    // POST: /Users/Edit
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxRequestBytes)]
    public async Task<IActionResult> Edit([Bind(Prefix = "Form")] EditClientViewModel form, string? search)
    {
        if (ModelState.IsValid)
        {
            if (await _userService.GetUserByIdAsync(form.Id) is not UserClient current)
            {
                return NotFound();
            }

            var (oldFront, oldBack) = (current.IdFrontFile, current.IdBackFile);
            try
            {
                await WithIdDocumentsAsync(form.IdFront, form.IdBack, (front, back) => _userService.UpdateClientAsync(new UserClient
                {
                    IdUser = form.Id,
                    Name = form.Name,
                    LastNamePaternal = form.LastNamePaternal,
                    LastNameMaternal = form.LastNameMaternal,
                    PhoneNum = form.PhoneNum,
                    Email = form.Email,
                    IdFrontFile = front,
                    IdBackFile = back
                }, form.AdminIds));

                if (form.IdFront != null) _idDocuments.Delete(oldFront);
                if (form.IdBack != null) _idDocuments.Delete(oldBack);
                return RedirectToAction(nameof(ListUsers), new { search });
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("", ex.Message);
            }
        }

        var list = await GetListAsync();
        list.Form = form;
        list.ShowForm = true;
        return View(nameof(ListUsers), list);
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

    // POST: /Users/Delete. Solo el superadmin, porque no se puede deshacer
    [HttpPost]
    [Authorize(Roles = Roles.SuperAdmin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(long id)
    {
        var client = await _userService.GetUserByIdAsync(id) as UserClient;

        if (await _userService.DeleteClientAsync(id))
        {
            _idDocuments.Delete(client?.IdFrontFile);
            _idDocuments.Delete(client?.IdBackFile);
        }
        else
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
    [RequestSizeLimit(MaxRequestBytes)]
    public async Task<IActionResult> Create(RegisterClientViewModel model)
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
            await WithIdDocumentsAsync(model.IdFront, model.IdBack, (front, back) =>
            {
                (client.IdFrontFile, client.IdBackFile) = (front, back);
                return _userService.RegisterClientAsync(client);
            });
            return RedirectToAction(nameof(ListUsers));
        }
        catch (InvalidOperationException ex)
        {
            // Si hay un error de negocio (ej. email duplicado), lo mostramos en la vista
            ModelState.AddModelError("", ex.Message);
            if (!IsSuperAdmin)
            {
                // Puede ser cliente de otro negocio: no se muestran sus datos
                ModelState.AddModelError("", "Si la persona ya tiene cuenta, pide al superadministrador que la agregue a tus clientes.");
            }
            return View(model);
        }
    }
}