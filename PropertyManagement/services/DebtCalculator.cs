namespace PropertyManagement.Services;

using Microsoft.EntityFrameworkCore;
using PropertyManagement.Data;
using PropertyManagement.Models;

public static class DebtCalculator{
    // Meses cobrados hasta hoy. Cada mes se cobra por adelantado: el primero en StartDate y los demás
    // el mismo día de cada mes, sin llegar a FinishDate
    public static int MonthsDue(Rent rent, DateTime today)
    {
        var start = rent.StartDate.Date;
        var months = 0;

        while (start.AddMonths(months) <= today.Date && start.AddMonths(months) < rent.FinishDate.Date)
        {
            months++;
        }

        return months;
    }

    // Día en que se cobra la siguiente mensualidad; null si el contrato ya no tiene más cobros.
    // La primera se paga al firmar, así que nunca es la de inicio
    public static DateTime? NextChargeDate(Rent rent, DateTime today)
    {
        var next = rent.StartDate.Date.AddMonths(Math.Max(1, MonthsDue(rent, today)));
        return rent.State == RentState.ACTIVE && next < rent.FinishDate.Date ? next : null;
    }

    // Parte de los descuentos que no cubre el depósito: se cobra al cliente.
    // Requiere tener cargados los DepositDeductions de la renta
    private static decimal DepositExcess(Rent rent) =>
        Math.Max(0, rent.DepositDeductions.Sum(d => d.Amount) - rent.Deposit);

    // Lo que se debe hoy de una renta: mensualidades cobradas y exceso del depósito, menos pagos.
    // Requiere tener cargados los DepositDeductions de la renta
    private static decimal Balance(Rent rent, decimal paid) =>
        MonthsDue(rent, DateTime.Today) * rent.Amount + DepositExcess(rent) - paid;

    // Lo que se debe hoy de cada renta indicada, por ID de renta
    public static async Task<Dictionary<long, decimal>> GetBalancesAsync(ApplicationDBContext context, List<Rent> rents)
    {
        var ids = rents.Select(r => r.IdRent).ToList();
        var paid = await context.Payments.Where(p => ids.Contains(p.IdRent))
            .GroupBy(p => p.IdRent)
            .Select(g => new { g.Key, Total = g.Sum(p => p.Amount) })
            .ToDictionaryAsync(p => p.Key, p => p.Total);

        return rents.ToDictionary(r => r.IdRent, r => Balance(r, paid.GetValueOrDefault(r.IdRent)));
    }

    public static async Task<decimal> GetBalanceAsync(ApplicationDBContext context, Rent rent)
    {
        var paid = await context.Payments.Where(p => p.IdRent == rent.IdRent).SumAsync(p => p.Amount);
        await context.Entry(rent).Collection(r => r.DepositDeductions).LoadAsync();
        return Balance(rent, paid);
    }

    // Lo máximo que se puede pagar: todas las mensualidades del contrato y el exceso del depósito, menos lo ya pagado
    public static async Task<decimal> GetRemainingTotalAsync(ApplicationDBContext context, Rent rent)
    {
        var paid = await context.Payments.Where(p => p.IdRent == rent.IdRent).SumAsync(p => p.Amount);
        await context.Entry(rent).Collection(r => r.DepositDeductions).LoadAsync();
        return MonthsDue(rent, rent.FinishDate) * rent.Amount + DepositExcess(rent) - paid;
    }

    // Recalcula entera la deuda del cliente, con todos los negocios, para que nunca se descuadre
    public static async Task UpdateAsync(ApplicationDBContext context, long clientId)
    {
        var rents = await context.Rents.IgnoreQueryFilters().AsNoTracking().Include(r => r.DepositDeductions).Where(r => r.IdClient == clientId).ToListAsync();
        var charged = rents.Sum(r => MonthsDue(r, DateTime.Today) * r.Amount + DepositExcess(r));
        var paid = await context.Payments.IgnoreQueryFilters().Where(p => p.Rent.IdClient == clientId).SumAsync(p => p.Amount);

        var client = await context.Clients.IgnoreQueryFilters().FirstAsync(c => c.IdUser == clientId);
        client.Debt = charged - paid;
        await context.SaveChangesAsync();
    }
}
