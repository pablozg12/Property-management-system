namespace PropertyManagement.services;

using Microsoft.EntityFrameworkCore;
using PropertyManagement.data;
using PropertyManagement.models;

public static class DebtCalculator{
    // Meses cobrados hasta hoy. Cada mes se cobra por adelantado: el primero en startDate y los demás
    // el mismo día de cada mes, sin llegar a finishDate
    public static int monthsDue(Rent rent, DateTime today)
    {
        var start = rent.startDate.Date;
        var months = 0;

        while (start.AddMonths(months) <= today.Date && start.AddMonths(months) < rent.finishDate.Date)
        {
            months++;
        }

        return months;
    }

    // Lo que se debe hoy de una renta: mensualidades cobradas menos pagos
    public static async Task<decimal> getBalanceAsync(ApplicationDBContext context, Rent rent)
    {
        var paid = await context.Payments.Where(p => p.IdRent == rent.IdRent).SumAsync(p => p.amount);
        return monthsDue(rent, DateTime.Today) * rent.amount - paid;
    }

    // Recalcula entera la deuda del cliente para que nunca se descuadre
    public static async Task updateAsync(ApplicationDBContext context, long clientId)
    {
        var rents = await context.Rents.Where(r => r.IdClient == clientId).ToListAsync();
        var charged = rents.Sum(r => monthsDue(r, DateTime.Today) * r.amount);
        var paid = await context.Payments.Where(p => p.rent.IdClient == clientId).SumAsync(p => p.amount);

        var client = await context.Clients.FirstAsync(c => c.IdUser == clientId);
        client.debt = charged - paid;
        await context.SaveChangesAsync();
    }
}
