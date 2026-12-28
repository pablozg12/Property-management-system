namespace PropertyManagement.Services;

using PropertyManagement.Data;
using PropertyManagement.Models;

public static class ClientLinks{
    // Permite que un administrador vea al cliente. No guarda los cambios
    public static async Task AddAsync(ApplicationDBContext context, long clientId, long adminId)
    {
        if (await context.ClientLinks.FindAsync(clientId, adminId) == null)
        {
            context.ClientLinks.Add(new ClientLink { IdClient = clientId, IdAdmin = adminId });
        }
    }
}
