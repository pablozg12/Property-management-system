using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PropertyManagement.Models;
using PropertyManagement.Services;
using PropertyManagement.ViewModels;

namespace PropertyManagement.Controllers;

[Authorize(Roles = Roles.Admin)]
public class PropertiesController : Controller
{
    private const int MaxPhotos = 6;

    private readonly PropertyService _propertyService;
    private readonly UserService _userService;
    private readonly PhotoStorage _photos;
    private readonly BuildingService _buildingService;

    public PropertiesController(PropertyService propertyService, UserService userService, PhotoStorage photos, BuildingService buildingService)
    {
        _propertyService = propertyService;
        _userService = userService;
        _photos = photos;
        _buildingService = buildingService;
    }

    // GET: /Properties
    public async Task<IActionResult> Index()
    {
        var cards = (await GetBuildingCardsAsync()).Concat(await GetPropertyCardsAsync());
        return View(new PropertyListViewModel { Cards = cards.OrderBy(c => c.Name).ToList() });
    }

    // GET: /Properties/Create
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        return await ShowFormAsync(new PropertyFormViewModel
        {
            IdOwner = long.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!)
        });
    }

    // GET: /Properties/Edit/5. Una casa, un local o un departamento
    [HttpGet]
    public async Task<IActionResult> Edit(long id)
    {
        var property = await _propertyService.GetPropertyByIdAsync(id);
        if (property == null)
        {
            return NotFound();
        }

        return await ShowFormAsync(new PropertyFormViewModel
        {
            Id = property.IdProperty,
            Type = property.Type,
            Name = property.Name,
            Description = property.Description ?? "",
            MonthlyPayment = property.MonthlyPayment,
            DailyPayment = property.DailyPayment,
            Zone = property.Zone,
            Address = property.Address,
            IdOwner = property.IdOwner,
            IdBuilding = property.IdBuilding
        });
    }

    // GET: /Properties/EditBuilding/5
    [HttpGet]
    public async Task<IActionResult> EditBuilding(long id)
    {
        var building = await _buildingService.GetBuildingByIdAsync(id);
        if (building == null)
        {
            return NotFound();
        }

        return await ShowFormAsync(new PropertyFormViewModel
        {
            Id = building.IdBuilding,
            IsBuilding = true,
            Type = PropertyType.APARTMENT,
            Name = building.Name,
            Description = building.Description ?? "",
            Zone = building.Zone,
            Address = building.Address,
            IdOwner = building.IdOwner,
            Apartments = building.Apartments.OrderBy(a => a.Name).Select(a => new ApartmentFormViewModel
            {
                Id = a.IdProperty,
                Name = a.Name,
                MonthlyPayment = a.MonthlyPayment,
                DailyPayment = a.DailyPayment,
                Description = a.Description ?? ""
            }).ToList()
        });
    }

    // POST: /Properties/Save. Agrega o, si llega con Id, edita
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(40_000_000)] // 6 fotos de 5 MB
    public async Task<IActionResult> Save(PropertyFormViewModel form)
    {
        List<string>? currentPhotos = [];
        if (form is { Id: long buildingId, IsBuilding: true })
        {
            currentPhotos = (await _buildingService.GetBuildingByIdAsync(buildingId))?.PhotoPaths.ToList();
        }
        else if (form.Id is long propertyId)
        {
            var current = await _propertyService.GetPropertyByIdAsync(propertyId);
            currentPhotos = current?.PhotoPaths.ToList();
            if (current != null && (current.Type == PropertyType.APARTMENT) != (form.Type == PropertyType.APARTMENT))
            {
                ModelState.AddModelError("", "Un departamento no se puede convertir en casa o local, ni al revés.");
            }
        }

        if (currentPhotos == null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return await ShowFormAsync(form);
        }

        var removed = currentPhotos.Intersect(form.RemovedPhotos).ToList(); // solo fotos de esta propiedad
        var kept = currentPhotos.Except(removed).ToList();
        var added = new List<string>();
        long? building;
        try
        {
            if (kept.Count + form.Photos.Count > MaxPhotos)
            {
                throw new InvalidOperationException($"Cada propiedad puede tener hasta {MaxPhotos} fotos.");
            }

            foreach (var photo in form.Photos)
            {
                added.Add(await _photos.SaveAsync(photo));
            }

            building = form.SavesBuilding
                ? await SaveBuildingAsync(form, [.. kept, .. added])
                : await SavePropertyAsync(form, [.. kept, .. added]);
        }
        catch (InvalidOperationException ex)
        {
            added.ForEach(_photos.Delete);
            ModelState.AddModelError("", ex.Message);
            return await ShowFormAsync(form);
        }

        removed.ForEach(_photos.Delete);
        return RedirectToBuildingOrList(building);
    }

    private async Task<long?> SaveBuildingAsync(PropertyFormViewModel form, List<string> photos)
    {
        var building = new Building
        {
            IdBuilding = form.Id ?? 0,
            IdOwner = form.IdOwner ?? 0,
            Name = form.Name,
            Zone = form.Zone,
            Address = form.Address,
            Description = form.Description,
            PhotoPaths = photos,
            Apartments = form.Apartments.Select(a => new Property
            {
                IdProperty = a.Id ?? 0,
                Name = a.Name,
                MonthlyPayment = a.MonthlyPayment!.Value,
                DailyPayment = a.DailyPayment,
                Description = a.Description
            }).ToList()
        };

        if (form.Id == null)
        {
            // Un departamento con Id solo tiene sentido al editar su edificio
            building.Apartments.ToList().ForEach(a => a.IdProperty = 0);
            await _buildingService.AddBuildingAsync(building);
        }
        else
        {
            await _buildingService.UpdateBuildingAsync(building);
        }

        return building.IdBuilding;
    }

    // Devuelve el edificio del departamento; null si es casa o local
    private async Task<long?> SavePropertyAsync(PropertyFormViewModel form, List<string> photos)
    {
        var property = new Property
        {
            IdProperty = form.Id ?? 0,
            IdOwner = form.IsApartment ? 0 : form.IdOwner ?? 0, // el dueño de un departamento es el de su edificio
            IdBuilding = form.IdBuilding,
            Name = form.Name,
            Type = form.Type!.Value,
            MonthlyPayment = form.MonthlyPayment!.Value,
            DailyPayment = form.DailyPayment,
            Description = form.Description,
            Zone = form.IsApartment ? null : form.Zone,
            Address = form.IsApartment ? null : form.Address,
            PhotoPaths = photos
        };

        if (form.Id == null)
        {
            await _propertyService.AddPropertyAsync(property);
        }
        else
        {
            await _propertyService.UpdatePropertyAsync(property);
        }

        return (await _propertyService.GetPropertyByIdAsync(property.IdProperty))?.IdBuilding;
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

        return RedirectToBuildingOrList((await _propertyService.GetPropertyByIdAsync(id))?.IdBuilding);
    }

    // POST: /Properties/Delete. Solo el superadmin, porque no se puede deshacer
    [HttpPost]
    [Authorize(Roles = Roles.SuperAdmin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(long id)
    {
        var property = await _propertyService.GetPropertyByIdAsync(id);
        var photos = property?.PhotoPaths.ToList() ?? [];
        var building = property?.IdBuilding;

        if (await _propertyService.DeletePropertyAsync(id))
        {
            photos.ForEach(_photos.Delete);
        }
        else
        {
            TempData["Error"] = "No se pudo eliminar: la propiedad no existe o tiene rentas registradas.";
        }

        return RedirectToBuildingOrList(building);
    }

    // POST: /Properties/DeleteBuilding. Solo el superadmin, y sin departamentos
    [HttpPost]
    [Authorize(Roles = Roles.SuperAdmin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteBuilding(long id)
    {
        var photos = (await _buildingService.GetBuildingByIdAsync(id))?.PhotoPaths.ToList() ?? [];

        if (await _buildingService.DeleteBuildingAsync(id))
        {
            photos.ForEach(_photos.Delete);
        }
        else
        {
            TempData["Error"] = "No se pudo eliminar: el edificio no existe o tiene departamentos.";
        }

        return RedirectToAction(nameof(Index));
    }

    private IActionResult RedirectToBuildingOrList(long? building)
    {
        return building == null
            ? RedirectToAction(nameof(Index))
            : RedirectToAction("Details", "Buildings", new { id = building });
    }

    // Llena lo que el formulario muestra pero no envía
    private async Task<IActionResult> ShowFormAsync(PropertyFormViewModel form)
    {
        var isSuperAdmin = User.IsInRole(Roles.SuperAdmin);

        if (form is { Id: long buildingId, IsBuilding: true })
        {
            var building = await _buildingService.GetBuildingByIdAsync(buildingId);
            form.CurrentPhotos = building?.PhotoPaths.ToList() ?? [];
            form.DeleteProblem = building?.Apartments.Count > 0 ? "Tiene departamentos: no se puede eliminar." : null;
        }
        else if (form.Id is long propertyId)
        {
            form.CurrentPhotos = (await _propertyService.GetPropertyByIdAsync(propertyId))?.PhotoPaths.ToList() ?? [];
            form.DeleteProblem = (await _propertyService.GetPropertyIdsWithHistoryAsync()).Contains(propertyId)
                ? "Tiene rentas registradas: no se puede eliminar." : null;
        }

        if (form.IsApartment)
        {
            form.Buildings = (await _buildingService.GetAllBuildingsAsync()).OrderBy(b => b.Name)
                .Select(b => new OwnerOption(b.IdBuilding, isSuperAdmin ? $"{b.Name} ({b.Owner.FullName})" : b.Name)).ToList();
        }
        else if (isSuperAdmin)
        {
            form.Owners = (await _userService.GetAdminsAsync()).Select(a => new OwnerOption(a.IdUser, a.FullName)).ToList();
        }

        return View("Form", form);
    }

    private async Task<List<PropertyCardViewModel>> GetPropertyCardsAsync()
    {
        var properties = await _propertyService.GetAllPropertiesAsync();
        var rentedIds = await _propertyService.GetRentedPropertyIdsAsync();

        return properties.Where(p => p.Type != PropertyType.APARTMENT).Select(p => new PropertyCardViewModel
        {
            Id = p.IdProperty,
            OwnerName = p.Owner.FullName,
            Name = p.Name,
            Photos = p.PhotoPaths.ToList(),
            IsAvailable = p.State == PropertyState.AVAILABLE,
            HasActiveRent = rentedIds.Contains(p.IdProperty)
        }).ToList();
    }

    private async Task<List<PropertyCardViewModel>> GetBuildingCardsAsync()
    {
        var buildings = await _buildingService.GetAllBuildingsAsync();

        return buildings.Select(b => new PropertyCardViewModel
        {
            Id = b.IdBuilding,
            IsBuilding = true,
            OwnerName = b.Owner.FullName,
            Name = b.Name,
            Photos = b.PhotoPaths.ToList(),
            Total = b.Apartments.Count,
            Available = b.Apartments.Count(a => a.State == PropertyState.AVAILABLE)
        }).ToList();
    }
}
