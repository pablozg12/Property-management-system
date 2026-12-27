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

    // Obtener las rentas activas con su propiedad y su cliente
    public async Task<List<Rent>> GetActiveRentsAsync(){
        return await _context.Rents
            .Include(r => r.Property).Include(r => r.Client).Include(r => r.DepositDeductions)
            .Where(r => r.State == RentState.ACTIVE)
            .ToListAsync();
    }

    // Lo que se debe hoy de cada renta, por ID de renta
    public Task<Dictionary<long, decimal>> GetBalancesAsync(List<Rent> rents) => DebtCalculator.GetBalancesAsync(_context, rents);

    // IDs de las rentas con algún pago además del que se hace al firmar
    public async Task<List<long>> GetRentIdsWithLaterPaymentsAsync(){
        return await _context.Payments.GroupBy(p => p.IdRent).Where(g => g.Count() > 1).Select(g => g.Key).ToListAsync();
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

        EnsureMinimumDuration(rent.StartDate, rent.FinishDate);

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

    // Corregir una renta activa. El inicio y el cliente solo se pueden cambiar mientras no haya más
    // pagos que el de la firma; la fecha de fin, siempre. Con null se conserva el valor actual
    public async Task<bool> UpdateRentAsync(long id, DateTime? startDate, DateTime finishDate, long? clientId)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var rent = await _context.Rents.FindAsync(id);
        if (rent == null)
        {
            return false;
        }

        if (rent.State != RentState.ACTIVE)
        {
            throw new InvalidOperationException("Una renta finalizada no se puede editar.");
        }

        var previousClient = rent.IdClient;
        var newStart = startDate?.Date ?? rent.StartDate;
        var newClient = clientId ?? previousClient;
        var startChanged = newStart.Date != rent.StartDate.Date;
        var finishChanged = finishDate.Date != rent.FinishDate.Date;

        if (startChanged || newClient != previousClient)
        {
            var payments = await _context.Payments.Where(p => p.IdRent == id).ToListAsync();
            if (payments.Count > 1)
            {
                throw new InvalidOperationException("La renta ya tiene pagos: solo se puede cambiar la fecha de fin.");
            }

            if (newClient != previousClient)
            {
                await EnsureClientIsFreeAsync(newClient);
                rent.IdClient = newClient;
            }

            rent.StartDate = newStart;
            foreach (var payment in payments)
            {
                payment.Residue = DebtCalculator.MonthsDue(rent, payment.PayDate) * rent.Amount - payment.Amount;
            }
        }

        if (startChanged || finishChanged)
        {
            EnsureMinimumDuration(newStart, finishDate);
            if (finishChanged && finishDate.Date <= DateTime.Today)
            {
                throw new InvalidOperationException("La fecha de fin debe ser posterior a hoy. Para terminar la renta, cancélala.");
            }

            rent.FinishDate = finishDate.Date;
            if (await DebtCalculator.GetRemainingTotalAsync(_context, rent) < 0)
            {
                throw new InvalidOperationException("El cliente ya pagó más meses de los que tendría el contrato.");
            }
        }

        await _context.SaveChangesAsync();
        await DebtCalculator.UpdateAsync(_context, rent.IdClient);
        if (rent.IdClient != previousClient)
        {
            await DebtCalculator.UpdateAsync(_context, previousClient);
        }
        await transaction.CommitAsync();
        return true;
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

    private static void EnsureMinimumDuration(DateTime startDate, DateTime finishDate)
    {
        if (finishDate.Date < startDate.Date.AddMonths(MinimumMonths))
        {
            throw new InvalidOperationException($"El contrato debe durar al menos {MinimumMonths} meses.");
        }
    }

    private async Task EnsureClientIsFreeAsync(long clientId)
    {
        var client = await _context.Clients.FirstOrDefaultAsync(c => c.IdUser == clientId);
        if (client == null)
        {
            throw new InvalidOperationException("El cliente no existe.");
        }

        if (client.State != ClientState.AVAILABLE)
        {
            throw new InvalidOperationException("El cliente no está disponible para rentar.");
        }

        if (await _context.Rents.AnyAsync(r => r.IdClient == clientId && r.State == RentState.ACTIVE))
        {
            throw new InvalidOperationException("El cliente ya tiene una renta activa.");
        }
    }

    // Comprueba que cliente y propiedad estén libres y marca la propiedad como ocupada
    private async Task ReserveAsync(Rent rent)
    {
        await EnsureClientIsFreeAsync(rent.IdClient);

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
