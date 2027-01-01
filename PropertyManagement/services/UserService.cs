namespace PropertyManagement.Services;

using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PropertyManagement.Data;
using PropertyManagement.Models;

public class UserService{
    private static readonly PasswordHasher<User> _hasher = new();

    private readonly ApplicationDBContext _context;

    public UserService(ApplicationDBContext context){
        _context = context;
    }

    // Obtener todos los usuarios (tanto admins como clientes)
    public async Task<List<User>> GetAllUsersAsync()
    {
        return await _context.Users.ToListAsync();
    }

    // Obtener los clientes con sus rentas y propiedades. Un administrador solo recibe los de su negocio
    public async Task<List<UserClient>> GetClientsAsync()
    {
        return await _context.Clients.Include(c => c.Links)
            .Include(c => c.Rents).ThenInclude(r => r.Property.Building)
            .Include(c => c.Rents).ThenInclude(r => r.DepositDeductions)
            .AsSplitQuery().ToListAsync();
    }

    // Lo que debe hoy cada cliente, contando solo las rentas que puede ver quien consulta
    public async Task<Dictionary<long, decimal>> GetDebtsAsync(List<UserClient> clients)
    {
        var balances = await DebtCalculator.GetBalancesAsync(_context, clients.SelectMany(c => c.Rents).ToList());
        return clients.ToDictionary(c => c.IdUser, c => c.Rents.Sum(r => balances[r.IdRent]));
    }

    // Clientes que también están en otro negocio: sus datos solo los cambia el superadmin
    public async Task<HashSet<long>> GetSharedClientIdsAsync()
    {
        return (await _context.ClientLinks.IgnoreQueryFilters()
            .Where(l => l.IdAdmin != _context.CurrentUserId).Select(l => l.IdClient).Distinct().ToListAsync()).ToHashSet();
    }

    // Obtener los administradores por nombre. Sin seguimiento: un error al editar no altera lo que se muestra
    public async Task<List<UserAdmin>> GetAdminsAsync()
    {
        return await _context.Admins.AsNoTracking().OrderBy(a => a.Name).ThenBy(a => a.LastNamePaternal).ToListAsync();
    }

    // Buscar un usuario por ID
    public async Task<User?> GetUserByIdAsync(long id)
    {
        return await _context.Users.FindAsync(id);
    }

    // Registrar un nuevo Cliente específicamente. La INE por los dos lados es obligatoria
    public async Task<UserClient> RegisterClientAsync(UserClient client)
    {
        if (string.IsNullOrEmpty(client.IdFrontFile) || string.IsNullOrEmpty(client.IdBackFile))
        {
            throw new InvalidOperationException("La INE es obligatoria por los dos lados.");
        }

        await PrepareNewUserAsync(client);

        // Queda en el negocio de quien lo registra
        if (_context.CurrentUserId != 0)
        {
            client.Links.Add(new ClientLink { IdAdmin = _context.CurrentUserId });
        }

        _context.Clients.Add(client);
        await _context.SaveChangesAsync();
        return client;
    }

    // Registrar un nuevo Admin específicamente
    public async Task<UserAdmin> RegisterAdminAsync(UserAdmin admin)
    {
        await PrepareNewUserAsync(admin);

        _context.Admins.Add(admin);
        await _context.SaveChangesAsync();
        return admin;
    }

    // Comprueba que el correo esté libre y reemplaza la contraseña por su hash
    private async Task PrepareNewUserAsync(User user)
    {
        user.Email = user.Email.Trim();

        if (await _context.Users.IgnoreQueryFilters().AnyAsync(u => u.Email == user.Email))
        {
            throw new InvalidOperationException("El correo ya está registrado.");
        }

        user.Password = _hasher.HashPassword(user, user.Password);
    }

    // Devuelve el usuario si el correo y la contraseña son correctos; si no, null
    public async Task<User?> AuthenticateAsync(string email, string password)
    {
        email = email.Trim();
        var user = await _context.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Email == email);
        if (user == null || !IsHashed(user.Password))
        {
            return null;
        }

        var result = _hasher.VerifyHashedPassword(user, user.Password, password);
        return result == PasswordVerificationResult.Failed ? null : user;
    }

    public async Task<bool> AnyAdminAsync()
    {
        return await _context.Admins.AnyAsync();
    }

    // Convierte a hash las contraseñas antiguas guardadas en texto plano
    public async Task<int> HashPlainPasswordsAsync()
    {
        var users = await _context.Users.ToListAsync();
        var pending = users.Where(u => !IsHashed(u.Password)).ToList();

        foreach (var user in pending)
        {
            user.Password = _hasher.HashPassword(user, user.Password);
        }

        await _context.SaveChangesAsync();
        return pending.Count;
    }

    // Formato de PasswordHasher (v3): base64 de 61 bytes que empieza por 0x01
    private static bool IsHashed(string password)
    {
        var bytes = new byte[61];
        return password.Length == 84
            && Convert.TryFromBase64String(password, bytes, out var length)
            && length == 61
            && bytes[0] == 0x01;
    }

    // Eliminar un usuario. Los clientes con rentas se conservan para no perder el historial
    public async Task<bool> DeleteUserAsync(long id)
    {
        var user = await _context.Users.FindAsync(id);
        if (user == null)
        {
            return false;
        }

        if (await _context.Rents.AnyAsync(r => r.IdClient == id))
        {
            return false;
        }

        _context.Users.Remove(user);
        await _context.SaveChangesAsync();
        return true;
    }

    // Eliminar un cliente sin rentas
    public async Task<bool> DeleteClientAsync(long id)
    {
        var client = await _context.Clients.Include(c => c.Rents).FirstOrDefaultAsync(u => u.IdUser == id);
        if (client == null)
        {
            return false;
        }

        if (client.Rents.Count > 0){
            return false;
        }

        _context.Clients.Remove(client);
        await _context.SaveChangesAsync();
        return true;
    }

    // Editar los datos de contacto de un cliente y, si se envía, su INE. adminIds son los negocios que
    // pueden verlo y solo los cambia el superadmin. El correo es también su usuario para iniciar sesión
    public async Task<bool> UpdateClientAsync(UserClient changes, List<long> adminIds)
    {
        var client = await _context.Clients.FindAsync(changes.IdUser);
        if (client == null)
        {
            return false;
        }

        if (_context.SeesAll)
        {
            await SetLinksAsync(client.IdUser, adminIds);
        }
        else if ((await GetSharedClientIdsAsync()).Contains(client.IdUser))
        {
            throw new InvalidOperationException("Los datos de este cliente solo los puede cambiar el superadministrador.");
        }

        await CopyContactDataAsync(changes, client);
        client.IdFrontFile = changes.IdFrontFile ?? client.IdFrontFile;
        client.IdBackFile = changes.IdBackFile ?? client.IdBackFile;

        await _context.SaveChangesAsync();
        return true;
    }

    // Los negocios que tienen rentas con el cliente siempre se conservan
    private async Task SetLinksAsync(long clientId, List<long> adminIds)
    {
        var required = await _context.Rents.Where(r => r.IdClient == clientId).Select(r => r.Property.IdOwner).Distinct().ToListAsync();
        var valid = await _context.Admins.Where(a => adminIds.Contains(a.IdUser)).Select(a => a.IdUser).ToListAsync();
        var wanted = required.Union(valid).ToList();

        var links = await _context.ClientLinks.Where(l => l.IdClient == clientId).ToListAsync();
        _context.ClientLinks.RemoveRange(links.Where(l => !wanted.Contains(l.IdAdmin)));
        foreach (var adminId in wanted)
        {
            await ClientLinks.AddAsync(_context, clientId, adminId);
        }
    }

    private async Task CopyContactDataAsync(User changes, User user)
    {
        var email = changes.Email.Trim();
        if (await _context.Users.IgnoreQueryFilters().AnyAsync(u => u.Email == email && u.IdUser != user.IdUser))
        {
            throw new InvalidOperationException("El correo ya está registrado.");
        }

        user.Name = changes.Name;
        user.LastNamePaternal = changes.LastNamePaternal;
        user.LastNameMaternal = changes.LastNameMaternal;
        user.PhoneNum = changes.PhoneNum;
        user.Email = email;
    }

    // Editar un administrador. La contraseña solo cambia si se escribe una nueva, y nadie puede
    // cambiar su propio tipo de cuenta (currentUserId es quien hace el cambio)
    public async Task<bool> UpdateAdminAsync(UserAdmin changes, string? newPassword, long currentUserId)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var admin = await _context.Admins.FindAsync(changes.IdUser);
        if (admin == null)
        {
            return false;
        }

        await CopyContactDataAsync(changes, admin);

        if (admin.IdUser != currentUserId && admin.IsSuperAdmin != changes.IsSuperAdmin)
        {
            if (!changes.IsSuperAdmin)
            {
                await EnsureAnotherSuperAdminAsync(admin.IdUser);
            }
            admin.IsSuperAdmin = changes.IsSuperAdmin;
        }

        if (!string.IsNullOrEmpty(newPassword))
        {
            admin.Password = _hasher.HashPassword(admin, newPassword);
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    // Dar o quitar el acceso a un administrador. Su sesión abierta se cierra en la siguiente petición
    public async Task<bool> SetAdminActiveAsync(long id, bool active, long currentUserId)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var admin = await _context.Admins.FindAsync(id);
        if (admin == null)
        {
            return false;
        }

        if (!active)
        {
            if (id == currentUserId)
            {
                throw new InvalidOperationException("No puedes quitarte tu propio acceso.");
            }
            await EnsureAnotherSuperAdminAsync(id);
        }

        admin.IsActive = active;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    // Siempre debe quedar alguien que pueda administrar el sistema
    private async Task EnsureAnotherSuperAdminAsync(long id)
    {
        if (!await _context.Admins.AnyAsync(a => a.IdUser != id && a.IsSuperAdmin && a.IsActive))
        {
            throw new InvalidOperationException("Debe quedar al menos un superadministrador con acceso.");
        }
    }

    // Cambiar si un cliente está disponible para rentar. El superadmin lo cambia para todos los
    // negocios; un administrador, solo para el suyo
    public async Task<bool> ChangeClientStateAsync(long id, ClientState newState)
    {
        var client = await _context.Clients.FindAsync(id);
        if (client == null)
        {
            return false;
        }

        if (_context.SeesAll)
        {
            client.State = newState;
        }
        else
        {
            var link = await _context.ClientLinks.FirstAsync(l => l.IdClient == id);
            link.IsBlocked = newState != ClientState.AVAILABLE;
        }

        await _context.SaveChangesAsync();
        return true;
    }
}