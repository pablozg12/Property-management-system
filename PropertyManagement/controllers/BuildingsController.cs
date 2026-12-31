using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyManagement.Models;
using PropertyManagement.Services;
using PropertyManagement.ViewModels;
using System.Security.Claims;

namespace PropertyManagement.Controllers;

[Authorize(Roles = Roles.Admin)]
public class BuildingsController : Controller{

    private const int MaxPhotos = 6;
    private readonly PropertyService _propertyService;
    private readonly BuildingService _buildingService;
    private readonly UserService _userService;
    private readonly PhotoStorage _photos;

    public BuildingsController(PropertyService propertyService, BuildingService buildingService, UserService userService, PhotoStorage photos)
    {
        _propertyService = propertyService;
        _buildingService = buildingService;
        _userService = userService;
        _photos = photos;
    }

    // GET: /Buildings/Details/5
    [HttpGet]
    [ValidateAntiForgeryToken]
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
                Name = a.Name,
                MonthlyPayment = a.MonthlyPayment,
                Status = rentedIds.Contains(a.IdProperty) ? "Rentado" : a.State == PropertyState.AVAILABLE ? "Disponible" : "No disponible"
            }).ToList()
        });
    }

    // Llena lo que el formulario muestra pero no envía
    private async Task<IActionResult> ShowFormAsync(BuildingFormViewModel form, List<string> currentPhotos)
    {
        form.CurrentPhotos = currentPhotos;
        if (User.IsInRole(Roles.SuperAdmin))
        {
            form.Owners = (await _userService.GetAdminsAsync()).Select(a => new OwnerOption(a.IdUser, a.FullName)).ToList();
        }
        return View("Form", form);
    }

    // GET: /Buildings/Create
    [HttpGet]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create()
    {
        var form = new BuildingFormViewModel
        {
            IdOwner = long.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!)
        };
        return await ShowFormAsync(form, []);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(long id)
    {
        var building = await _buildingService.GetBuildingByIdAsync(id);
        if (building == null){
            return NotFound();
        }

        var form = new BuildingFormViewModel{
            Id = building.IdBuilding,
            Name = building.Name,
            Zone = building.Zone,
            Address = building.Address,
            Description = building.Description ?? "",
            IdOwner = building.IdOwner
        };

        return await ShowFormAsync(form, building.PhotoPaths.ToList());
    }

    // POST: /Buildings/Save. Agrega el edificio o, si llega con Id, lo edita
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(40_000_000)] // 6 fotos de 5 MB
    public async Task<IActionResult> Save(BuildingFormViewModel form)
    {
        var currentPhotos = new List<string>();
        if (form.Id != null)
        {
            var current = await _buildingService.GetBuildingByIdAsync(form.Id.Value);
            if (current == null)
            {
                return NotFound();
            }
            currentPhotos = current.PhotoPaths.ToList();
        }

        if (!ModelState.IsValid)
        {
            return await ShowFormAsync(form, currentPhotos);
        }

        var removed = currentPhotos.Intersect(form.RemovedPhotos).ToList(); // solo fotos de este edificio
        var kept = currentPhotos.Except(removed).ToList();
        var added = new List<string>();
        var building = new Building
        {
            IdBuilding = form.Id ?? 0,
            IdOwner = form.IdOwner ?? 0,
            Name = form.Name ?? "",
            Zone = form.Zone ?? "",
            Address = form.Address ?? "",
            Description = form.Description ?? ""
        };

        try
        {
            if (kept.Count + form.Photos.Count > MaxPhotos)
            {
                throw new InvalidOperationException($"Cada edificio puede tener hasta {MaxPhotos} fotos.");
            }

            foreach (var photo in form.Photos)
            {
                added.Add(await _photos.SaveAsync(photo));
            }

            building.PhotoPaths = [.. kept, .. added];

            if (form.Id == null)
            {
                await _buildingService.AddBuildingAsync(building);
            }
            else
            {
                await _buildingService.UpdateBuildingAsync(building);
            }
        }
        catch (InvalidOperationException ex)
        {
            added.ForEach(_photos.Delete);
            ModelState.AddModelError("", ex.Message);
            return await ShowFormAsync(form, currentPhotos);
        }

        removed.ForEach(_photos.Delete);
        return RedirectToAction(nameof(Details), new { id = building.IdBuilding });
    }
}
