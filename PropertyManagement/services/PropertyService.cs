namespace PropertyManagement.Services;

using Microsoft.EntityFrameworkCore;
using PropertyManagement.Data;
using PropertyManagement.Models;

public class PropertyService{
    private readonly ApplicationDBContext _context;

    public PropertyService(ApplicationDBContext context){
        _context = context;
    }

    // Obtener todas las propiedades
    public async Task<List<Property>> GetAllPropertiesAsync(){
        return await _context.Properties.ToListAsync();
    }

    // IDs de las propiedades con alguna renta, activa o finalizada
    public async Task<List<long>> GetPropertyIdsWithHistoryAsync(){
        return await _context.Rents.Select(r => r.IdProperty).Distinct().ToListAsync();
    }

    // Buscar una propiedad por ID
    public async Task<Property?> GetPropertyByIdAsync(long id){
        return await _context.Properties.FindAsync(id);
    }

    // Registrar una propiedad
    public async Task AddPropertyAsync(Property property){
        if(string.IsNullOrWhiteSpace(property.Name) || string.IsNullOrWhiteSpace(property.Description)){
            throw new InvalidOperationException("El nombre y la descripción son obligatorios.");
        }

        MoneyRules.EnsureValid(property.MonthlyPayment);

        _context.Properties.Add(property);
        await _context.SaveChangesAsync();
    }

    // Editar una propiedad. El nuevo monto no cambia las rentas ya registradas
    public async Task<bool> UpdatePropertyAsync(Property changes){
        MoneyRules.EnsureValid(changes.MonthlyPayment);

        var property = await _context.Properties.FindAsync(changes.IdProperty);
        if (property == null)
        {
            return false;
        }

        property.Name = changes.Name;
        property.Type = changes.Type;
        property.MonthlyPayment = changes.MonthlyPayment;
        property.Description = changes.Description;
        if (changes.PhotoPaths.Count > 0)
        {
            property.PhotoPaths = changes.PhotoPaths;
        }

        await _context.SaveChangesAsync();
        return true;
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