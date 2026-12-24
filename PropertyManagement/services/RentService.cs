namespace PropertyManagement.Services;

using System.Data;
using Microsoft.EntityFrameworkCore;
using PropertyManagement.Data;
using PropertyManagement.Models;

public class RentService{
    private readonly ApplicationDBContext _context;

    public RentService(ApplicationDBContext context){
        _context = context;
    }

    // Obtener todas las rentas
    public async Task<List<Rent>> GetAllRentsAsync(){
        return await _context.Rents.ToListAsync();
    }

    // Obtener las rentas de un cliente
    public async Task<List<Rent>> GetAllUserRentsAsync(long clientId){
        var client = await _context.Clients.Include(c => c.Rents).FirstOrDefaultAsync(u => u.IdUser == clientId);
        if (client == null){
            throw new InvalidOperationException("El cliente no existe.");
        }
        return client.Rents.ToList();
    }

    // Buscar una renta por ID
    public async Task<Rent?> GetRentByIdAsync(long id)
    {
        return await _context.Rents.FindAsync(id);
    }

    // Registrar una renta. rent.Amount es el pago mensual: cada mes se suma a la deuda del cliente
    public async Task AddRentAsync(Rent rent){

        MoneyRules.EnsureValid(rent.Amount);

        if(rent.FinishDate <= rent.StartDate){
            throw new InvalidOperationException("La fecha final debe ser posterior a la inicial.");
        }

        // Serializable: evita que dos registros simultáneos renten la misma propiedad
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        await ReserveAsync(rent);
        _context.Rents.Add(rent);
        await _context.SaveChangesAsync();

        await DebtCalculator.UpdateAsync(_context, rent.IdClient);
        await transaction.CommitAsync();
    }

    // Eliminar una renta registrada por error: no puede estar activa ni tener pagos
    public async Task<bool> DeleteRentAsync(long id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var rent = await _context.Rents.FindAsync(id);
        if (rent == null)
        {
            return false;
        }

        if(rent.State == RentState.ACTIVE || await _context.Payments.AnyAsync(p => p.IdRent == id)){
            return false;
        }

        _context.Rents.Remove(rent);
        await _context.SaveChangesAsync();

        await DebtCalculator.UpdateAsync(_context, rent.IdClient);
        await transaction.CommitAsync();
        return true;
    }

    // Finalizar una renta: libera la propiedad y deja de cobrar mensualidades
    public async Task<bool> ChangeRentStateAsync(long id, RentState newState)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var rent = await _context.Rents.Include(r => r.Property).FirstOrDefaultAsync(r => r.IdRent == id);
        if (rent == null)
        {
            return false;
        }

        if (rent.State == newState)
        {
            return true;
        }

        if (newState == RentState.ACTIVE)
        {
            throw new InvalidOperationException("Una renta finalizada no se puede reactivar. Registra una nueva.");
        }

        rent.State = newState;
        rent.Property.State = PropertyState.AVAILABLE;

        // FinishDate es el primer día sin cobro: se usa mañana para no anular una mensualidad que toque hoy
        var tomorrow = DateTime.Today.AddDays(1);
        if (rent.FinishDate > tomorrow)
        {
            rent.FinishDate = tomorrow;
        }

        await _context.SaveChangesAsync();
        await DebtCalculator.UpdateAsync(_context, rent.IdClient);
        await transaction.CommitAsync();
        return true;
    }

    // Comprueba que cliente y propiedad estén libres y marca la propiedad como ocupada
    private async Task ReserveAsync(Rent rent)
    {
        if (!await _context.Clients.AnyAsync(c => c.IdUser == rent.IdClient))
        {
            throw new InvalidOperationException("El cliente no existe.");
        }

        if (await _context.Rents.AnyAsync(r => r.IdClient == rent.IdClient && r.State == RentState.ACTIVE))
        {
            throw new InvalidOperationException("El cliente ya tiene una renta activa.");
        }

        var property = await _context.Properties.FirstOrDefaultAsync(p => p.IdProperty == rent.IdProperty);
        if (property == null)
        {
            throw new InvalidOperationException("La propiedad no existe.");
        }

        if (property.State != PropertyState.AVAILABLE
            || await _context.Rents.AnyAsync(r => r.IdProperty == rent.IdProperty && r.State == RentState.ACTIVE))
        {
            throw new InvalidOperationException("La propiedad no está disponible.");
        }

        property.State = PropertyState.NOT_AVAILABLE;
        rent.State = RentState.ACTIVE;
    }
}
