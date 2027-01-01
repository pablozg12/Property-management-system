using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyManagement.Models;
using PropertyManagement.Services;
using PropertyManagement.ViewModels;

namespace PropertyManagement.Controllers;

// Página de un edificio con sus departamentos. Se agregan y editan en PropertiesController
[Authorize(Roles = Roles.Admin)]
public class BuildingsController : Controller{

    private readonly PropertyService _propertyService;
    private readonly BuildingService _buildingService;

    public BuildingsController(PropertyService propertyService, BuildingService buildingService)
    {
        _propertyService = propertyService;
        _buildingService = buildingService;
    }

    // GET: /Buildings/Details/5
    [HttpGet]
    public async Task<IActionResult> Details(long id)
    {
        var building = await _buildingService.GetBuildingByIdAsync(id);
        if (building == null){
            return NotFound();
        }

        var rentedIds = await _propertyService.GetRentedPropertyIdsAsync();

        return View(new BuildingDetailsViewModel
        {
            Id = building.IdBuilding,
            Name = building.Name,
            Zone = building.Zone,
            Address = building.Address,
            Description = building.Description,
            OwnerName = building.Owner.FullName,
            Apartments = building.Apartments.OrderBy(a => a.Name).Select(a => new ApartmentRowViewModel{
                Id = a.IdProperty,
                Name = a.Name,
                MonthlyPayment = a.MonthlyPayment,
                DailyPayment = a.DailyPayment,
                IsAvailable = a.State == PropertyState.AVAILABLE,
                HasActiveRent = rentedIds.Contains(a.IdProperty),
                Status = rentedIds.Contains(a.IdProperty) ? "Rentado" : a.State == PropertyState.AVAILABLE ? "Disponible" : "No disponible"
            }).ToList()
        });
    }
}
