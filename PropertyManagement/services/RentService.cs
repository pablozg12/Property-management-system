namespace PropertyManagement.Services;

using System.Data;
using Microsoft.EntityFrameworkCore;
using PropertyManagement.Data;
using PropertyManagement.Models;

public class RentService{
    // Periodos mínimos que se pueden elegir. Si se cancela antes, el cliente pierde el depósito
    public static readonly int[] MinimumMonthsOptions = [1, 3, 6];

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
            .Include(r => r.Property.Owner).Include(r => r.Property.Building).Include(r => r.Client).Include(r => r.DepositDeductions)
            .Where(r => r.State == RentState.ACTIVE)
            .ToListAsync();
    }

    // Rentas finalizadas cuyo depósito falta por liquidar
    public async Task<List<Rent>> GetUnsettledRentsAsync(){
        return await _context.Rents.Include(r => r.Property.Owner).Include(r => r.Property.Building).Include(r => r.Client)
            .Where(r => r.State != RentState.ACTIVE && r.DepositSettledAt == null)
            .ToListAsync();
    }

    // Una renta con su propiedad, su cliente y los descuentos del depósito
    public async Task<Rent?> GetRentDetailsAsync(long id){
        return await _context.Rents
            .Include(r => r.Property.Owner).Include(r => r.Property.Building).Include(r => r.Client).Include(r => r.DepositDeductions)
            .FirstOrDefaultAsync(r => r.IdRent == id);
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
    public async Task AddRentAsync(Rent rent){

        MoneyRules.EnsureValid(rent.Amount);

        EnsureNotPast(rent.StartDate);
        EnsureMinimumDuration(rent.StartDate, rent.FinishDate, rent.MinimumMonths);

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
            Details = "Primer mes"
        });
        await _context.SaveChangesAsync();

        await DebtCalculator.UpdateAsync(_context, rent.IdClient);
        await transaction.CommitAsync();
    }

    // Corregir una renta activa. El inicio, el periodo mínimo y el cliente solo se pueden cambiar mientras no
    // haya más pagos que el de la firma; la fecha de fin, siempre. Con null se conserva el valor actual
    public async Task<bool> UpdateRentAsync(long id, DateTime? startDate, DateTime finishDate, int? minimumMonths, long? clientId)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var rent = await _context.Rents.Include(r => r.Property).FirstOrDefaultAsync(r => r.IdRent == id);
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
        var newMinimum = minimumMonths ?? rent.MinimumMonths;
        var minimumChanged = newMinimum != rent.MinimumMonths;
        var startChanged = newStart.Date != rent.StartDate.Date;
        var finishChanged = finishDate.Date != rent.FinishDate.Date;

        if (startChanged)
        {
            EnsureNotPast(newStart);
        }

        if (startChanged || minimumChanged || newClient != previousClient)
        {
            var payments = await _context.Payments.Where(p => p.IdRent == id).ToListAsync();
            if (payments.Count > 1)
            {
                throw new InvalidOperationException("La renta ya tiene pagos: solo se puede cambiar la fecha de fin.");
            }

            if (newClient != previousClient)
            {
                await EnsureClientIsFreeAsync(newClient, rent.Property.IdOwner);
                await ClientLinks.AddAsync(_context, newClient, rent.Property.IdOwner);
                rent.IdClient = newClient;
            }

            rent.StartDate = newStart;
            rent.MinimumMonths = newMinimum;
            foreach (var payment in payments)
            {
                payment.Residue = DebtCalculator.MonthsDue(rent, payment.PayDate) * rent.Amount - payment.Amount;
            }
        }

        if (startChanged || finishChanged || minimumChanged)
        {
            EnsureMinimumDuration(newStart, finishDate, newMinimum);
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
    // Antes del periodo mínimo se pierde el depósito; después queda pendiente de liquidar con SettleDepositAsync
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

        Finish(rent);

        await _context.SaveChangesAsync();
        await DebtCalculator.UpdateAsync(_context, rent.IdClient);
        await transaction.CommitAsync();
        return true;
    }

    // Liquidar el depósito de una renta ya finalizada, tras evaluar el departamento (daños, luz, agua
    // y limpieza). Devuelve el importe que hay que entregar al cliente
    public Task<decimal> SettleDepositAsync(long id, List<DepositDeduction> deductions) => SettleAsync(id, deductions, finish: false);

    // Finalizar la renta y liquidar el depósito a la vez: o se guardan las dos cosas o ninguna
    public Task<decimal> FinishAndSettleAsync(long id, List<DepositDeduction> deductions) => SettleAsync(id, deductions, finish: true);

    private async Task<decimal> SettleAsync(long id, List<DepositDeduction> deductions, bool finish)
    {
        foreach (var deduction in deductions)
        {
            MoneyRules.EnsureValid(deduction.Amount);
        }

        // Serializable: evita liquidar dos veces el mismo depósito
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var rent = await _context.Rents.Include(r => r.Property).FirstOrDefaultAsync(r => r.IdRent == id);
        if (rent == null)
        {
            throw new InvalidOperationException("La renta no existe.");
        }

        if (rent.State == RentState.ACTIVE)
        {
            if (!finish)
            {
                throw new InvalidOperationException("Finaliza la renta antes de liquidar el depósito.");
            }

            if (LosesDeposit(rent))
            {
                throw new InvalidOperationException("No se ha cumplido el periodo mínimo: el depósito no se devuelve.");
            }

            Finish(rent);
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

    // Si la renta se cancela hoy, el cliente pierde el depósito
    public static bool LosesDeposit(Rent rent) => DateTime.Today < rent.StartDate.Date.AddMonths(rent.MinimumMonths);

    public static string MonthsText(int months) => months == 1 ? "1 mes" : $"{months} meses";

    private static void Finish(Rent rent)
    {
        rent.State = RentState.NOT_ACTIVE;
        rent.Property.State = PropertyState.AVAILABLE;

        if (LosesDeposit(rent))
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
    }

    private static void EnsureNotPast(DateTime startDate)
    {
        if (startDate.Date < DateTime.Today)
        {
            throw new InvalidOperationException("La fecha de inicio no puede ser anterior a hoy.");
        }
    }

    private static void EnsureMinimumDuration(DateTime startDate, DateTime finishDate, int minimumMonths)
    {
        if (!MinimumMonthsOptions.Contains(minimumMonths))
        {
            throw new InvalidOperationException("Elige un periodo mínimo válido.");
        }

        if (finishDate.Date < startDate.Date.AddMonths(minimumMonths))
        {
            throw new InvalidOperationException($"El contrato debe durar al menos {MonthsText(minimumMonths)}.");
        }
    }

    // Un cliente puede rentar con varios dueños, pero solo una propiedad a la vez con cada uno
    private async Task EnsureClientIsFreeAsync(long clientId, long ownerId)
    {
        var client = await _context.Clients.FirstOrDefaultAsync(c => c.IdUser == clientId);
        if (client == null)
        {
            throw new InvalidOperationException("El cliente no existe.");
        }

        if (client.State != ClientState.AVAILABLE
            || await _context.ClientLinks.AnyAsync(l => l.IdClient == clientId && l.IdAdmin == ownerId && l.IsBlocked))
        {
            throw new InvalidOperationException("El cliente no está disponible para rentar.");
        }

        if (await _context.Rents.AnyAsync(r => r.IdClient == clientId && r.State == RentState.ACTIVE && r.Property.IdOwner == ownerId))
        {
            throw new InvalidOperationException("El cliente ya tiene una renta activa con este dueño.");
        }
    }

    // Comprueba que cliente y propiedad estén libres y marca la propiedad como ocupada
    private async Task ReserveAsync(Rent rent)
    {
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

        await EnsureClientIsFreeAsync(rent.IdClient, property.IdOwner);
        await ClientLinks.AddAsync(_context, rent.IdClient, property.IdOwner);

        property.State = PropertyState.NOT_AVAILABLE;
        rent.State = RentState.ACTIVE;
    }
}
