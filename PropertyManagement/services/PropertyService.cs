namespace PropertyManagement.Services;

using System.Data;
using Microsoft.EntityFrameworkCore;
using PropertyManagement.Data;
using PropertyManagement.Models;

public class PropertyService{
    private readonly ApplicationDBContext _context;

    public PropertyService(ApplicationDBContext context){
        _context = context;
    }

    // Obtener las propiedades con su dueño. Un administrador solo recibe las suyas
    public async Task<List<Property>> GetAllPropertiesAsync(){
        return await _context.Properties.Include(p => p.Owner).Include(p => p.Building).ToListAsync();
    }

    //Propiedades libres de todos los dueños, para el catálogo de clientes
    public async Task<List<Property>> GetAvailablePropertiesAsync(){
        return await _context.Properties.IgnoreQueryFilters().Include(p => p.Building)
        .Where(p => p.State == PropertyState.AVAILABLE && p.Owner.IsActive)
        .ToListAsync();
    }

    // Una propiedad del catálogo; null si no existe o ya no está disponible
    public async Task<Property?> GetAvailablePropertyAsync(long id){
        return await _context.Properties.IgnoreQueryFilters().Include(p => p.Building)
            .FirstOrDefaultAsync(p => p.IdProperty == id && p.State == PropertyState.AVAILABLE && p.Owner.IsActive);
    }

    // IDs de las propiedades con alguna renta, activa o finalizada
    public async Task<List<long>> GetPropertyIdsWithHistoryAsync(){
        return await _context.Rents.Select(r => r.IdProperty).Distinct().ToListAsync();
    }

    // Buscar una propiedad por ID
    public async Task<Property?> GetPropertyByIdAsync(long id){
        return await _context.Properties.FindAsync(id);
    }

    // Registrar una propiedad. Solo el superadmin puede elegir a otro dueño
    public async Task AddPropertyAsync(Property property){
        EnsureComplete(property);

        if (!_context.SeesAll || property.IdOwner == 0)
        {
            property.IdOwner = _context.CurrentUserId;
        }
        await OwnerTransfer.EnsureOwnerExistsAsync(_context, property.IdOwner);
        await PlaceAsync(property, property.IdBuilding, property.IdOwner);

        _context.Properties.Add(property);
        await _context.SaveChangesAsync();
    }

    public static void EnsureComplete(Property property)
    {
        if (string.IsNullOrWhiteSpace(property.Name) || string.IsNullOrWhiteSpace(property.Description))
        {
            throw new InvalidOperationException("El nombre y la descripción son obligatorios.");
        }

        MoneyRules.EnsureValid(property.MonthlyPayment);
        if (property.DailyPayment is decimal daily)
        {
            MoneyRules.EnsureValid(daily);
        }
    }

    // Editar una propiedad. El nuevo monto no cambia las rentas ya registradas.
    // El superadmin también puede pasarla a otro dueño; con IdOwner 0 se conserva el actual.
    // Si se indica un edificio, manda el dueño del edificio
    public async Task<bool> UpdatePropertyAsync(Property changes){
        MoneyRules.EnsureValid(changes.MonthlyPayment);
        if (changes.DailyPayment is decimal daily)
        {
            MoneyRules.EnsureValid(daily);
        }

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var property = await _context.Properties.FindAsync(changes.IdProperty);
        if (property == null)
        {
            return false;
        }

        property.Name = changes.Name;
        property.Type = changes.Type;
        property.MonthlyPayment = changes.MonthlyPayment;
        property.DailyPayment = changes.DailyPayment;
        property.Description = changes.Description;
        property.PhotoPaths = changes.PhotoPaths;

        property.Zone = changes.Zone;
        property.Address = changes.Address;

        var owner = _context.SeesAll && changes.IdOwner != 0 ? changes.IdOwner : property.IdOwner;
        if (owner != property.IdOwner)
        {
            await OwnerTransfer.EnsureOwnerExistsAsync(_context, owner);
        }
        await PlaceAsync(property, changes.IdBuilding, owner);

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    // Un departamento siempre está en un edificio y es del dueño de ese edificio. Sin edificio indicado,
    // conserva el suyo o va al edificio "Sin edificio" de su dueño. Las casas y los locales no tienen
    private async Task PlaceAsync(Property property, long? buildingId, long ownerId)
    {
        if (property.Type != PropertyType.APARTMENT)
        {
            property.IdBuilding = null;
        }
        else if (buildingId != null)
        {
            var building = await _context.Buildings.FirstOrDefaultAsync(b => b.IdBuilding == buildingId)
                ?? throw new InvalidOperationException("El edificio no existe.");
            property.IdBuilding = building.IdBuilding;
            ownerId = building.IdOwner;
        }
        else if (property.IdBuilding == null || ownerId != property.IdOwner)
        {
            property.Building = await _context.Buildings.FirstOrDefaultAsync(b => b.IdOwner == ownerId && b.Name == Building.DefaultName)
                ?? new Building { IdOwner = ownerId, Name = Building.DefaultName };
        }

        if (property.IdProperty == 0)
        {
            property.IdOwner = ownerId;
        }
        else if (ownerId != property.IdOwner)
        {
            await OwnerTransfer.MoveAsync(_context, [property], ownerId);
        }
    }

    // Eliminar una propiedad. Las que tienen rentas se conservan para no perder el historial
    public async Task<bool> DeletePropertyAsync(long id)
    {
        var property = await _context.Properties.FindAsync(id);
        if (property == null)
        {
            return false;
        }

        if(await _context.Rents.AnyAsync(r => r.IdProperty == id)){
            return false;
        }

        _context.Properties.Remove(property);
        await _context.SaveChangesAsync();
        return true;
    }

    // Cambiar el estado de una propiedad
    public async Task<bool> ChangePropertyStateAsync(long id, PropertyState newState)
    {
        var property = await _context.Properties.FindAsync(id);
        if (property == null)
        {
            return false;
        }

        // Una propiedad con una renta activa no se puede marcar como disponible
        if (newState == PropertyState.AVAILABLE
            && await _context.Rents.AnyAsync(r => r.IdProperty == id && r.State == RentState.ACTIVE))
        {
            return false;
        }

        property.State = newState;

        await _context.SaveChangesAsync();
        return true;
    }

    // IDs de las propiedades con una renta activa
    public async Task<List<long>> GetRentedPropertyIdsAsync(){
        return await _context.Rents.Where(r => r.State == RentState.ACTIVE).Select(r => r.IdProperty).ToListAsync();
    }
}