using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyManagement.Models;
using PropertyManagement.Services;
using PropertyManagement.ViewModels;

namespace PropertyManagement.Controllers;

[Authorize(Roles = Roles.Admin)]
public class RentsController : Controller
{
    private readonly RentService _rentService;
    private readonly PropertyService _propertyService;
    private readonly UserService _userService;

    public RentsController(RentService rentService, PropertyService propertyService, UserService userService)
    {
        _rentService = rentService;
        _propertyService = propertyService;
        _userService = userService;
    }

    // GET: /Rents. Solo rentas activas
    public async Task<IActionResult> Index()
    {
        return View(await GetListAsync());
    }

    // POST: /Rents/Save. Registra la renta o, si llega con Id, la edita
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save([Bind(Prefix = "Form")] RentFormViewModel form)
    {
        if (ModelState.IsValid)
        {
            try
            {
                if (form.Id == null)
                {
                    await AddAsync(form);
                }
                else if (!await _rentService.UpdateRentAsync(form.Id.Value, form.StartDate, form.FinishDate!.Value, form.IdClient))
                {
                    return NotFound();
                }

                return RedirectToAction(nameof(Index));
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("", ex.Message);
            }
        }

        var list = await GetListAsync();
        list.Form = form;
        list.ShowForm = true;
        return View(nameof(Index), list);
    }

    // POST: /Rents/Cancel
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(long id)
    {
        if (!await _rentService.ChangeRentStateAsync(id, RentState.NOT_ACTIVE))
        {
            TempData["Error"] = "La renta ya no existe.";
            return RedirectToAction(nameof(Index));
        }

        var rent = await _rentService.GetRentByIdAsync(id);
        TempData["Notice"] = rent!.DepositSettledAt != null
            ? "Renta cancelada. El depósito no se devuelve."
            : "Renta cancelada. Queda pendiente liquidar el depósito.";
        return RedirectToAction(nameof(Index));
    }

    // El importe sale de la propiedad y no del formulario
    private async Task AddAsync(RentFormViewModel form)
    {
        var property = await _propertyService.GetPropertyByIdAsync(form.IdProperty!.Value)
            ?? throw new InvalidOperationException("La propiedad no existe.");

        await _rentService.AddRentAsync(new Rent
        {
            IdProperty = property.IdProperty,
            IdClient = form.IdClient!.Value,
            Amount = property.MonthlyPayment,
            StartDate = form.StartDate!.Value.Date,
            FinishDate = form.FinishDate!.Value.Date
        }, form.PayMethod!.Value);
    }

    private async Task<RentListViewModel> GetListAsync()
    {
        var rents = await _rentService.GetActiveRentsAsync();
        var balances = await _rentService.GetBalancesAsync(rents);
        var withLaterPayments = await _rentService.GetRentIdsWithLaterPaymentsAsync();
        var rentedIds = rents.Select(r => r.IdProperty).ToHashSet();
        var tenantIds = rents.Select(r => r.IdClient).ToHashSet();
        var properties = await _propertyService.GetAllPropertiesAsync();
        var clients = await _userService.GetClientsAsync();

        return new RentListViewModel
        {
            Rents = rents.OrderBy(r => r.Property.Name).Select(r => new RentRowViewModel
            {
                Id = r.IdRent,
                PropertyName = r.Property.Name,
                IdClient = r.IdClient,
                ClientName = FullName(r.Client),
                StartDate = r.StartDate,
                FinishDate = r.FinishDate,
                IsPaid = balances[r.IdRent] <= 0,
                HasLaterPayments = withLaterPayments.Contains(r.IdRent),
                LosesDeposit = DateTime.Today < r.StartDate.Date.AddMonths(RentService.MinimumMonths)
            }).ToList(),
            Properties = properties.Where(p => p.State == PropertyState.AVAILABLE && !rentedIds.Contains(p.IdProperty))
                .OrderBy(p => p.Name).Select(p => new RentPropertyOption(p.IdProperty, p.Name, p.MonthlyPayment)).ToList(),
            Clients = clients.Where(c => c.State == ClientState.AVAILABLE && !tenantIds.Contains(c.IdUser))
                .Select(c => new RentClientOption(c.IdUser, FullName(c))).OrderBy(c => c.Name).ToList()
        };
    }

    private static string FullName(User user) => $"{user.Name} {user.LastNamePaternal} {user.LastNameMaternal}".Trim();
}
