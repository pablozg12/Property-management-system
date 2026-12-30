namespace PropertyManagement.Services;

using Microsoft.EntityFrameworkCore;
using PropertyManagement.Data;
using PropertyManagement.Models;

public static class OwnerTransfer{
    // Pasa las propiedades de un dueño a otro, con sus rentas y sus inquilinos. No guarda los cambios
    public static async Task MoveAsync(ApplicationDBContext context, List<Property> properties, long newOwner)
    {
        if (properties.Count == 0)
        {
            return;
        }

        var oldOwner = properties[0].IdOwner;
        var ids = properties.Select(p => p.IdProperty).ToList();
        var rents = await context.Rents.Where(r => ids.Contains(r.IdProperty)).ToListAsync();
        var tenants = rents.Where(r => r.State == RentState.ACTIVE).Select(r => r.IdClient).ToList();

        if (await context.Rents.AnyAsync(r =>
            tenants.Contains(r.IdClient) && r.State == RentState.ACTIVE && r.Property.IdOwner == newOwner))
        {
            throw new InvalidOperationException(tenants.Count == 1
                ? "El inquilino ya tiene una renta activa con el nuevo dueño."
                : "Uno de los inquilinos ya tiene una renta activa con el nuevo dueño.");
        }

        foreach (var clientId in rents.Select(r => r.IdClient).Distinct())
        {
            await ClientLinks.AddAsync(context, clientId, newOwner);

            // El dueño anterior deja de verlo si no le renta nada más
            if (!await context.Rents.AnyAsync(r => r.IdClient == clientId
                && !ids.Contains(r.IdProperty) && r.Property.IdOwner == oldOwner))
            {
                await context.ClientLinks.Where(l => l.IdClient == clientId && l.IdAdmin == oldOwner).ExecuteDeleteAsync();
            }
        }

        properties.ForEach(p => p.IdOwner = newOwner);
    }

    public static async Task EnsureOwnerExistsAsync(ApplicationDBContext context, long id)
    {
        if (!await context.Admins.AnyAsync(a => a.IdUser == id))
        {
            throw new InvalidOperationException("Elige un dueño válido.");
        }
    }
}
