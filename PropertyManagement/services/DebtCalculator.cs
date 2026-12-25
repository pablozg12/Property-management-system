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

    // Lo que se debe hoy de una renta: mensualidades cobradas menos pagos
    public static async Task<decimal> GetBalanceAsync(ApplicationDBContext context, Rent rent)
    {
        var paid = await context.Payments.Where(p => p.IdRent == rent.IdRent).SumAsync(p => p.Amount);
        return MonthsDue(rent, DateTime.Today) * rent.Amount - paid;
    }

    // Lo máximo que se puede pagar: todas las mensualidades del contrato menos lo ya pagado
    public static async Task<decimal> GetRemainingTotalAsync(ApplicationDBContext context, Rent rent)
    {
        var paid = await context.Payments.Where(p => p.IdRent == rent.IdRent).SumAsync(p => p.Amount);
        return MonthsDue(rent, rent.FinishDate) * rent.Amount - paid;
    }

    // Recalcula entera la deuda del cliente para que nunca se descuadre
    public static async Task UpdateAsync(ApplicationDBContext context, long clientId)
    {
        var rents = await context.Rents.Where(r => r.IdClient == clientId).ToListAsync();
        var charged = rents.Sum(r => MonthsDue(r, DateTime.Today) * r.Amount);
        var paid = await context.Payments.Where(p => p.Rent.IdClient == clientId).SumAsync(p => p.Amount);

        var client = await context.Clients.FirstAsync(c => c.IdUser == clientId);
        client.Debt = charged - paid;
        await context.SaveChangesAsync();
    }
}
