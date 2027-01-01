using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyManagement.Models;
using PropertyManagement.Services;
using PropertyManagement.ViewModels;

namespace PropertyManagement.Controllers;

[Authorize(Roles = Roles.Client)]
public class CatalogController : Controller
{
    private readonly PropertyService _propertyService;

    public CatalogController(PropertyService propertyService){
        _propertyService = propertyService;
    }

    // GET: /Catalog
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var properties = await _propertyService.GetAvailablePropertiesAsync();
        return View(properties.OrderBy(p => p.MonthlyPayment).Select(ToItem).ToList());
    }

    // Lo que puede ver un cliente de una propiedad. Lo usan la lista y el detalle
    private static CatalogItemViewModel ToItem(Property p) => new()
    {
        Id = p.IdProperty,
        Name = p.DisplayName,
        Type = p.Type,
        MonthlyPayment = p.MonthlyPayment,
        DailyPayment = p.DailyPayment,
        Description = p.Description,
        Photos = p.PhotoPaths.Concat(p.Building?.PhotoPaths ?? []).ToList(),
        Zone = p.Building?.Zone ?? p.Zone,
        Address = p.Building?.Address ?? p.Address
    };

    [HttpGet]
    public async Task<IActionResult> Details(long id){
        var property = await _propertyService.GetAvailablePropertyAsync(id);
        if (property == null){
            return NotFound();
        }

        return View(new CatalogDetailsViewModel { Item = ToItem(property)});
    }
}