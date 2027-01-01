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

        var items = properties.OrderBy(p => p.MonthlyPayment).Select(p => new CatalogItemViewModel
        {
            Id = p.IdProperty,
            Name = p.DisplayName,
            Type = p.Type,
            MonthlyPayment = p.MonthlyPayment,
            Description = p.Description,
            Photos = p.PhotoPaths.Concat(p.Building?.PhotoPaths ?? []).ToList(),
            Zone = p.Building?.Zone ?? p.Zone,
        }).ToList();

        return View(items);
    }
}