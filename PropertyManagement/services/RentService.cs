namespace PropertyManagement.Services;

using System.Data;
using Microsoft.EntityFrameworkCore;
using PropertyManagement.Data;
using PropertyManagement.Models;

public class RentService{
    // Duración mínima del contrato. Si se cancela antes, el cliente pierde el depósito
    public const int MinimumMonths = 6;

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

    // Registrar una renta. rent.Amount es el pago mensual: cada mes se suma a la deuda del cliente.
    // Al firmar se paga el doble: el primer mes (queda como pago) y un depósito del mismo importe
    public async Task AddRentAsync(Rent rent, PayMethod payMethod){

        MoneyRules.EnsureValid(rent.Amount);

        if(rent.FinishDate.Date < rent.StartDate.Date.AddMonths(MinimumMonths)){
            throw new InvalidOperationException($"El contrato debe durar al menos {MinimumMonths} meses.");
        }

        // Serializable: evita que dos registros simultáneos renten la misma propiedad
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        await ReserveAsync(rent);
        rent.Deposit = rent.Amount;
        rent.DepositRefund = 0;
        rent.DepositSettledAt = null;
        _context.Rents.Add(rent);
        _context.Payments.Add(new Payment
        {
            Rent = rent,
            Amount = rent.Amount,
            Residue = (DebtCalculator.MonthsDue(rent, DateTime.Today) - 1) * rent.Amount,
            PayDate = DateTime.Now,
            PayMethod = payMethod,
            Details = "Primer mes"
        });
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

    // Finalizar una renta: libera la propiedad y deja de cobrar mensualidades.
    // Antes de los 6 meses se pierde el depósito; después queda pendiente de liquidar con SettleDepositAsync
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

        if (DateTime.Today < rent.StartDate.Date.AddMonths(MinimumMonths))
        {
            rent.DepositRefund = 0;
            rent.DepositSettledAt = DateTime.Now;
        }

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

    // Liquidar el depósito tras evaluar el departamento (daños, luz, agua y limpieza).
    // Devuelve el importe que hay que entregar al cliente
    public async Task<decimal> SettleDepositAsync(long id, List<DepositDeduction> deductions)
    {
        foreach (var deduction in deductions)
        {
            MoneyRules.EnsureValid(deduction.Amount);
        }

        // Serializable: evita liquidar dos veces el mismo depósito
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var rent = await _context.Rents.FindAsync(id);
        if (rent == null)
        {
            throw new InvalidOperationException("La renta no existe.");
        }

        if (rent.State == RentState.ACTIVE)
        {
            throw new InvalidOperationException("Finaliza la renta antes de liquidar el depósito.");
        }

        if (rent.DepositSettledAt != null)
        {
            throw new InvalidOperationException("El depósito ya está liquidado.");
        }

        foreach (var deduction in deductions)
        {
            deduction.IdRent = id;
            _context.DepositDeductions.Add(deduction);
        }

        // Si los descuentos superan el depósito, no se devuelve nada y la diferencia se suma a la deuda
        rent.DepositRefund = Math.Max(0, rent.Deposit - deductions.Sum(d => d.Amount));
        rent.DepositSettledAt = DateTime.Now;

        await _context.SaveChangesAsync();
        await DebtCalculator.UpdateAsync(_context, rent.IdClient);
        await transaction.CommitAsync();
        return rent.DepositRefund;
    }

    // Comprueba que cliente y propiedad estén libres y marca la propiedad como ocupada
    private async Task ReserveAsync(Rent rent)
    {
        var client = await _context.Clients.FirstOrDefaultAsync(c => c.IdUser == rent.IdClient);
        if (client == null)
        {
            throw new InvalidOperationException("El cliente no existe.");
        }

        if (client.State != ClientState.AVAILABLE)
        {
            throw new InvalidOperationException("El cliente no está disponible para rentar.");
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
