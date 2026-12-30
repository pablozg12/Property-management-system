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
        return await _context.Properties.Include(p => p.Owner).ToListAsync();
    }

    //Propiedades libres de todos los dueños, para el catálogo de clientes
    public async Task<List<Property>> GetAvailablePropertiesAsync(){
        return await _context.Properties.IgnoreQueryFilters()
        .Where(p => p.State == PropertyState.AVAILABLE && p.Owner.IsActive)
        .ToListAsync();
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
        if(string.IsNullOrWhiteSpace(property.Name) || string.IsNullOrWhiteSpace(property.Description)){
            throw new InvalidOperationException("El nombre y la descripción son obligatorios.");
        }

        MoneyRules.EnsureValid(property.MonthlyPayment);

        if (!_context.SeesAll || property.IdOwner == 0)
        {
            property.IdOwner = _context.CurrentUserId;
        }
        await EnsureOwnerExistsAsync(property.IdOwner);

        _context.Properties.Add(property);
        await _context.SaveChangesAsync();
    }

    // Editar una propiedad. El nuevo monto no cambia las rentas ya registradas.
    // El superadmin también puede pasarla a otro dueño; con IdOwner 0 se conserva el actual
    public async Task<bool> UpdatePropertyAsync(Property changes){
        MoneyRules.EnsureValid(changes.MonthlyPayment);

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var property = await _context.Properties.FindAsync(changes.IdProperty);
        if (property == null)
        {
            return false;
        }

        property.Name = changes.Name;
        property.Type = changes.Type;
        property.MonthlyPayment = changes.MonthlyPayment;
        property.Description = changes.Description;
        property.PhotoPaths = changes.PhotoPaths;

        if (_context.SeesAll && changes.IdOwner != 0 && changes.IdOwner != property.IdOwner)
        {
            await TransferAsync(property, changes.IdOwner);
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    // Pasa la propiedad, sus rentas y sus inquilinos a otro dueño
    private async Task TransferAsync(Property property, long newOwner)
    {
        await EnsureOwnerExistsAsync(newOwner);

        var rents = await _context.Rents.Where(r => r.IdProperty == property.IdProperty).ToListAsync();
        var tenant = rents.FirstOrDefault(r => r.State == RentState.ACTIVE)?.IdClient;
        if (tenant != null && await _context.Rents.AnyAsync(r =>
            r.IdClient == tenant && r.State == RentState.ACTIVE && r.Property.IdOwner == newOwner))
        {
            throw new InvalidOperationException("El inquilino ya tiene una renta activa con el nuevo dueño.");
        }

        foreach (var clientId in rents.Select(r => r.IdClient).Distinct())
        {
            await ClientLinks.AddAsync(_context, clientId, newOwner);

            // El dueño anterior deja de verlo si no le renta nada más
            if (!await _context.Rents.AnyAsync(r => r.IdClient == clientId
                && r.IdProperty != property.IdProperty && r.Property.IdOwner == property.IdOwner))
            {
                await _context.ClientLinks.Where(l => l.IdClient == clientId && l.IdAdmin == property.IdOwner).ExecuteDeleteAsync();
            }
        }

        property.IdOwner = newOwner;
    }

    private async Task EnsureOwnerExistsAsync(long id)
    {
        if (!await _context.Admins.AnyAsync(a => a.IdUser == id))
        {
            throw new InvalidOperationException("Elige un dueño válido.");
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