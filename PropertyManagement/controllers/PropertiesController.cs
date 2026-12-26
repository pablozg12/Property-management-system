using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyManagement.Models;
using PropertyManagement.Services;
using PropertyManagement.ViewModels;

namespace PropertyManagement.Controllers;

[Authorize(Roles = Roles.Admin)]
public class PropertiesController : Controller
{
    private readonly PropertyService _propertyService;

    public PropertiesController(PropertyService propertyService)
    {
        _propertyService = propertyService;
    }

    // GET: /Properties
    public async Task<IActionResult> Index()
    {
        var properties = await _propertyService.GetAllPropertiesAsync();
        var rentedIds = await _propertyService.GetRentedPropertyIdsAsync();

        var cards = properties.OrderBy(p => p.Name).Select(p => new PropertyCardViewModel
        {
            Id = p.IdProperty,
            Name = p.Name,
            Photo = p.PhotoPaths.FirstOrDefault(),
            IsAvailable = p.State == PropertyState.AVAILABLE,
            HasActiveRent = rentedIds.Contains(p.IdProperty)
        }).ToList();

        return View(cards);
    }

    // POST: /Properties/ChangeState/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeState(long id, bool available)
    {
        var state = available ? PropertyState.AVAILABLE : PropertyState.NOT_AVAILABLE;

        if (!await _propertyService.ChangePropertyStateAsync(id, state))
        {
            TempData["Error"] = "No se pudo cambiar: la propiedad no existe o tiene una renta activa.";
        }

        return RedirectToAction(nameof(Index));
    }
}