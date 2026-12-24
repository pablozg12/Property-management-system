namespace PropertyManagement.services;

using Microsoft.EntityFrameworkCore;
using PropertyManagement.data;
using PropertyManagement.models;

public class PropertyService{
    private readonly ApplicationDBContext _context;

    public PropertyService(ApplicationDBContext context){
        _context = context;
    }

    //Obtain all the properties
    public async Task<List<Property>> getAllPropertiesAsync(){
        return await _context.Properties.ToListAsync();
    }

    //Obtain a property by ID
    public async Task<Property?> getPropertyByIdAsync(long id){
        return await _context.Properties.FindAsync(id);
    }

    //Register a property
    public async Task addPropertyAsync(Property property){
        if(string.IsNullOrWhiteSpace(property.name) || string.IsNullOrWhiteSpace(property.description)){
            throw new InvalidOperationException("El nombre y la descripción son obligatorios.");
        }

        MoneyRules.ensureValid(property.monthlyPayment);

        _context.Properties.Add(property);
        await _context.SaveChangesAsync();
    }

    //Delete a property. Properties with rents are kept to preserve the history
    public async Task<bool> deletePropertyAsync(long id)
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

    //Change property's state
    public async Task<bool> changePropertyStateAsync(long id, propertyState newState)
    {
        var property = await _context.Properties.FindAsync(id);
        if (property == null)
        {
            return false;
        }

        //A property with an active rent can't be marked as available
        if (newState == propertyState.AVAILABLE
            && await _context.Rents.AnyAsync(r => r.IdProperty == id && r.state == rentState.ACTIVE))
        {
            return false;
        }

        property.state = newState;

        await _context.SaveChangesAsync();
        return true;
    }
}