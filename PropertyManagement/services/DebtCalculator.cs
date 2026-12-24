namespace PropertyManagement.services;

using Microsoft.EntityFrameworkCore;
using PropertyManagement.data;

public static class DebtCalculator{
    // Deuda = total de las rentas del cliente menos lo pagado. Se recalcula entera para que nunca se descuadre
    public static async Task updateAsync(ApplicationDBContext context, long clientId)
    {
        var rented = await context.Rents.Where(r => r.IdClient == clientId).SumAsync(r => r.amount);
        var paid = await context.Payments.Where(p => p.rent.IdClient == clientId).SumAsync(p => p.amount);

        var client = await context.Clients.FirstAsync(c => c.IdUser == clientId);
        client.debt = rented - paid;
        await context.SaveChangesAsync();
    }
}
