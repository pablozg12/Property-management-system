namespace PropertyManagement.services;

using System.Data;
using Microsoft.EntityFrameworkCore;
using PropertyManagement.data;
using PropertyManagement.models;

public class RentService{
    private readonly ApplicationDBContext _context;

    public RentService(ApplicationDBContext context){
        _context = context;
    }

    //Obtain all rents
    public async Task<List<Rent>> getAllRentsAsync(){
        return await _context.Rents.ToListAsync();
    }

    //Obtain all rents of a user
    public async Task<List<Rent>> getAllUserRentsAsync(long clientId){
        var client = await _context.Clients.Include(c => c.rents).FirstOrDefaultAsync(u => u.IdUser == clientId);
        if (client == null || client.rents == null){
            throw new InvalidOperationException("This client doesn't have a rent.");
        }
        return client.rents.ToList();
    }

    // Buscar una renta por ID
    public async Task<Rent?> getRentByIdAsync(long id)
    {
        return await _context.Rents.FindAsync(id);
    }

    //Registrar una renta. rent.amount es el pago mensual: cada mes se suma a la deuda del cliente
    public async Task addRentAsync(Rent rent){

        MoneyRules.ensureValid(rent.amount);

        if(rent.finishDate <= rent.startDate){
            throw new InvalidOperationException("La fecha final debe ser posterior a la inicial.");
        }

        // Serializable: evita que dos registros simultáneos renten la misma propiedad
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        await reserveAsync(rent);
        _context.Rents.Add(rent);
        await _context.SaveChangesAsync();

        await DebtCalculator.updateAsync(_context, rent.IdClient);
        await transaction.CommitAsync();
    }

    // Eliminar una renta registrada por error: no puede estar activa ni tener pagos
    public async Task<bool> deleteRentAsync(long id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var rent = await _context.Rents.FindAsync(id);
        if (rent == null)
        {
            return false;
        }

        if(rent.state == rentState.ACTIVE || await _context.Payments.AnyAsync(p => p.IdRent == id)){
            return false;
        }

        _context.Rents.Remove(rent);
        await _context.SaveChangesAsync();

        await DebtCalculator.updateAsync(_context, rent.IdClient);
        await transaction.CommitAsync();
        return true;
    }

    //Finalizar una renta: libera la propiedad y deja de cobrar mensualidades
    public async Task<bool> changeRentStateAsync(long id, rentState newState)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var rent = await _context.Rents.Include(r => r.property).FirstOrDefaultAsync(r => r.IdRent == id);
        if (rent == null)
        {
            return false;
        }

        if (rent.state == newState)
        {
            return true;
        }

        if (newState == rentState.ACTIVE)
        {
            throw new InvalidOperationException("Una renta finalizada no se puede reactivar. Registra una nueva.");
        }

        rent.state = newState;
        rent.property.state = propertyState.AVAILABLE;

        // finishDate es el primer día sin cobro: se usa mañana para no anular una mensualidad que toque hoy
        var tomorrow = DateTime.Today.AddDays(1);
        if (rent.finishDate > tomorrow)
        {
            rent.finishDate = tomorrow;
        }

        await _context.SaveChangesAsync();
        await DebtCalculator.updateAsync(_context, rent.IdClient);
        await transaction.CommitAsync();
        return true;
    }

    // Comprueba que cliente y propiedad estén libres y marca la propiedad como ocupada
    private async Task reserveAsync(Rent rent)
    {
        if (!await _context.Clients.AnyAsync(c => c.IdUser == rent.IdClient))
        {
            throw new InvalidOperationException("El cliente no existe.");
        }

        if (await _context.Rents.AnyAsync(r => r.IdClient == rent.IdClient && r.state == rentState.ACTIVE))
        {
            throw new InvalidOperationException("El cliente ya tiene una renta activa.");
        }

        var property = await _context.Properties.FirstOrDefaultAsync(p => p.IdProperty == rent.IdProperty);
        if (property == null)
        {
            throw new InvalidOperationException("La propiedad no existe.");
        }

        if (property.state != propertyState.AVAILABLE
            || await _context.Rents.AnyAsync(r => r.IdProperty == rent.IdProperty && r.state == rentState.ACTIVE))
        {
            throw new InvalidOperationException("La propiedad no está disponible.");
        }

        property.state = propertyState.NOT_AVAILABLE;
        rent.state = rentState.ACTIVE;
    }
}
