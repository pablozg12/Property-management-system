using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyManagement.Models;
using PropertyManagement.Services;
using PropertyManagement.ViewModels;

namespace PropertyManagement.Controllers;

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
    public async Task<IActionResult> Details(long id)
    {
        var building = await _buildingService.GetBuildingByIdAsync(id);
        if (building == null){
            return NotFound();
        }

        var rentedIds = await _propertyService.GetRentedPropertyIdsAsync();

        return View(new BuildingDetailsViewModel
        {
            Name = building.Name,
            Zone = building.Zone,
            Address = building.Address,
            Description = building.Description,
            OwnerName = building.Owner.FullName,
            Apartments = building.Apartments.OrderBy(a => a.Name).Select(a => new ApartmentRowViewModel{
                Name = a.Name,
                MonthlyPayment = a.MonthlyPayment,
                Status = rentedIds.Contains(a.IdProperty) ? "Rentado" : a.State == PropertyState.AVAILABLE ? "Disponible" : "No disponible"
            }).ToList()
        });
    }
}
