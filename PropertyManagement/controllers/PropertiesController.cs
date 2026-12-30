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
        return View(await GetListAsync());
    }

    // POST: /Properties/Save. Agrega la propiedad o, si llega con Id, la edita
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(40_000_000)] // 6 fotos de 5 MB
    public async Task<IActionResult> Save([Bind(Prefix = "Form")] PropertyFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return await ShowFormAsync(form);
        }

        Property? current = null;
        if (form.Id != null)
        {
            current = await _propertyService.GetPropertyByIdAsync(form.Id.Value);
            if (current == null)
            {
                return NotFound();
            }
        }

        var currentPhotos = current?.PhotoPaths.ToList() ?? [];
        var removed = currentPhotos.Intersect(form.RemovedPhotos).ToList(); // solo fotos de esta propiedad
        var kept = currentPhotos.Except(removed).ToList();
        var added = new List<string>();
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

            var property = new Property
            {
                IdProperty = form.Id ?? 0,
                IdOwner = form.IdOwner ?? 0,
                Name = form.Name,
                Type = form.Type!.Value,
                MonthlyPayment = form.MonthlyPayment!.Value,
                Description = form.Description,
                PhotoPaths = [.. kept, .. added]
            };

            if (current == null)
            {
                await _propertyService.AddPropertyAsync(property);
            }
            else
            {
                await _propertyService.UpdatePropertyAsync(property);
            }
        }
        catch (InvalidOperationException ex)
        {
            added.ForEach(_photos.Delete);
            ModelState.AddModelError("", ex.Message);
            return await ShowFormAsync(form);
        }

        removed.ForEach(_photos.Delete);
        return RedirectToAction(nameof(Index));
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

    // POST: /Properties/Delete. Solo el superadmin, porque no se puede deshacer
    [HttpPost]
    [Authorize(Roles = Roles.SuperAdmin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(long id)
    {
        var photos = (await _propertyService.GetPropertyByIdAsync(id))?.PhotoPaths.ToList() ?? [];

        if (await _propertyService.DeletePropertyAsync(id))
        {
            photos.ForEach(_photos.Delete);
        }
        else
        {
            TempData["Error"] = "No se pudo eliminar: la propiedad no existe o tiene rentas registradas.";
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> ShowFormAsync(PropertyFormViewModel form)
    {
        var list = await GetListAsync();
        list.Form = form;
        list.ShowForm = true;
        return View(nameof(Index), list);
    }

    private async Task<PropertyListViewModel> GetListAsync()
    {

        var list = new PropertyListViewModel {
            Buildings = await GetBuildingAsync(),
            Cards = await GetCardsAsync()
        };

        if (User.IsInRole(Roles.SuperAdmin))
        {
            list.Owners = (await _userService.GetAdminsAsync()).Select(a => new OwnerOption(a.IdUser, a.FullName)).ToList();
        }
        return list;
    }

    private async Task<List<PropertyCardViewModel>> GetCardsAsync()
    {
        var properties = await _propertyService.GetAllPropertiesAsync();
        var rentedIds = await _propertyService.GetRentedPropertyIdsAsync();
        var historyIds = await _propertyService.GetPropertyIdsWithHistoryAsync();

        return properties.OrderBy(p => p.Name).Select(p => new PropertyCardViewModel
        {
            Id = p.IdProperty,
            IdOwner = p.IdOwner,
            OwnerName = p.Owner.FullName,
            Name = p.Name,
            Type = p.Type,
            MonthlyPayment = p.MonthlyPayment,
            Description = p.Description,
            Photos = p.PhotoPaths.ToList(),
            IsAvailable = p.State == PropertyState.AVAILABLE,
            HasActiveRent = rentedIds.Contains(p.IdProperty),
            HasHistory = historyIds.Contains(p.IdProperty)
        }).ToList();
    }

    private async Task<List<BuildingCardViewModel>> GetBuildingAsync(){
        var buildings = await _buildingService.GetAllBuildingsAsync();

        return buildings.OrderBy(b => b.Name).Select(b => new BuildingCardViewModel{
            Id = b.IdBuilding,
            Name = b.Name,
            Zone = b.Zone,
            OwnerName = b.Owner.FullName,
            Photo = b.PhotoPaths.FirstOrDefault(),
            Total = b.Apartments.Count,
            Available = b.Apartments.Count(a => a.State == PropertyState.AVAILABLE)
        }).ToList();
    }
}
