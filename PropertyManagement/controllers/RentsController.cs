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
                    var id = await AddAsync(form);
                    TempData["Notice"] = "Renta registrada.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                if (!await _rentService.UpdateRentAsync(form.Id.Value, form.StartDate, form.FinishDate!.Value, form.MinimumMonths, form.IdClient))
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

    // GET: /Rents/Details/5. Resumen de la renta
    public async Task<IActionResult> Details(long id)
    {
        var details = await GetDetailsAsync(id);
        return details == null ? NotFound() : View(details);
    }

    // POST: /Rents/Cancel. Con el periodo mínimo cumplido, primero hay que evaluar el departamento
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(long id)
    {
        var rent = await _rentService.GetRentByIdAsync(id);
        if (rent == null)
        {
            TempData["Error"] = "La renta ya no existe.";
            return RedirectToAction(nameof(Index));
        }

        if (rent.State == RentState.ACTIVE && RentService.LosesDeposit(rent))
        {
            await _rentService.ChangeRentStateAsync(id, RentState.NOT_ACTIVE);
            TempData["Notice"] = "Renta cancelada. No se cumplió el periodo mínimo: el depósito no se devuelve.";
            return RedirectToAction(nameof(Details), new { id });
        }

        return RedirectToAction(nameof(Settle), new { id });
    }

    // GET: /Rents/Settle/5. Formulario con los descuentos del depósito
    [HttpGet]
    public async Task<IActionResult> Settle(long id)
    {
        var details = await GetDetailsAsync(id);
        if (details == null)
        {
            return NotFound();
        }

        if (details.Rent.DepositSettledAt != null || (details.Rent.State == RentState.ACTIVE && RentService.LosesDeposit(details.Rent)))
        {
            return RedirectToAction(nameof(Details), new { id });
        }

        return View(new SettleDepositPageViewModel { Details = details });
    }

    // POST: /Rents/Settle/5. Cancela la renta, si sigue activa, y liquida el depósito
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Settle(long id, [Bind(Prefix = "Form")] SettleDepositViewModel form)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await _rentService.FinishAndSettleAsync(id, form.ToDeductions());
                TempData["Notice"] = "Renta cancelada y depósito liquidado.";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError("", ex.Message);
            }
        }

        var details = await GetDetailsAsync(id);
        return details == null ? NotFound() : View(new SettleDepositPageViewModel { Details = details, Form = form });
    }

    private async Task<RentDetailsViewModel?> GetDetailsAsync(long id)
    {
        var rent = await _rentService.GetRentDetailsAsync(id);
        if (rent == null)
        {
            return null;
        }

        return new RentDetailsViewModel
        {
            Rent = rent,
            ClientName = rent.Client.FullName,
            NextChargeDate = DebtCalculator.NextChargeDate(rent, DateTime.Today),
            Balance = (await _rentService.GetBalancesAsync([rent]))[id]
        };
    }

    // El importe sale de la propiedad y no del formulario
    private async Task<long> AddAsync(RentFormViewModel form)
    {
        var property = await _propertyService.GetPropertyByIdAsync(form.IdProperty!.Value)
            ?? throw new InvalidOperationException("La propiedad no existe.");

        var rent = new Rent
        {
            IdProperty = property.IdProperty,
            IdClient = form.IdClient!.Value,
            Amount = property.MonthlyPayment,
            StartDate = form.StartDate!.Value.Date,
            FinishDate = form.FinishDate!.Value.Date,
            MinimumMonths = form.MinimumMonths!.Value
        };
        await _rentService.AddRentAsync(rent);
        return rent.IdRent;
    }

    private async Task<RentListViewModel> GetListAsync()
    {
        var rents = await _rentService.GetActiveRentsAsync();
        var balances = await _rentService.GetBalancesAsync(rents);
        var withLaterPayments = await _rentService.GetRentIdsWithLaterPaymentsAsync();
        var unsettled = await _rentService.GetUnsettledRentsAsync();
        var rentedIds = rents.Select(r => r.IdProperty).ToHashSet();
        var busyOwners = rents.ToLookup(r => r.IdClient, r => r.Property.IdOwner);
        var properties = await _propertyService.GetAllPropertiesAsync();
        var owners = properties.Select(p => p.IdOwner).ToHashSet();
        var clients = await _userService.GetClientsAsync();

        return new RentListViewModel
        {
            Rents = rents.OrderBy(r => r.Property.DisplayName).Select(r => new RentRowViewModel
            {
                Id = r.IdRent,
                PropertyName = r.Property.DisplayName,
                IdOwner = r.Property.IdOwner,
                OwnerName = r.Property.Owner.FullName,
                IdClient = r.IdClient,
                ClientName = r.Client.FullName,
                StartDate = r.StartDate,
                FinishDate = r.FinishDate,
                MinimumMonths = r.MinimumMonths,
                IsPaid = balances[r.IdRent] <= 0,
                HasLaterPayments = withLaterPayments.Contains(r.IdRent),
                LosesDeposit = RentService.LosesDeposit(r)
            }).ToList(),
            Unsettled = unsettled.OrderBy(r => r.Property.DisplayName)
                .Select(r => new UnsettledRentViewModel(r.IdRent, r.Property.DisplayName, r.Property.Owner.FullName, r.Client.FullName)).ToList(),
            Properties = properties.Where(p => p.State == PropertyState.AVAILABLE && !rentedIds.Contains(p.IdProperty))
                .OrderBy(p => p.DisplayName).Select(p => new RentPropertyOption(p.IdProperty, p.DisplayName, p.MonthlyPayment, p.IdOwner, p.Owner.FullName)).ToList(),
            // Se omite a quien ya renta con todos los dueños; si el superadmin elige una propiedad, la página oculta al resto
            Clients = clients.Where(c => c.State == ClientState.AVAILABLE
                    && !owners.All(o => busyOwners[c.IdUser].Contains(o) || c.Links.Any(l => l.IdAdmin == o && l.IsBlocked)))
                .Select(c => new RentClientOption(c.IdUser, c.FullName, busyOwners[c.IdUser].ToList())).OrderBy(c => c.Name).ToList()
        };
    }
}
