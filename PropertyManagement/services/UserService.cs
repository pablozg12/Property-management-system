namespace PropertyManagement.services;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PropertyManagement.data;
using PropertyManagement.models;

public class UserService{
    private static readonly PasswordHasher<User> _hasher = new();

    private readonly ApplicationDBContext _context;

    public UserService(ApplicationDBContext context){
        _context = context;
    }

    // Obtener todos los usuarios (tanto admins como clientes)
    public async Task<List<User>> getAllUsersAsync()
    {
        return await _context.Users.ToListAsync();
    }

    // Buscar un usuario por ID
    public async Task<User?> GetUserByIdAsync(long id)
    {
        return await _context.Users.FindAsync(id);
    }

    // Registrar un nuevo Cliente específicamente
    public async Task<UserClient> registerClientAsync(UserClient client)
    {
        await prepareNewUserAsync(client);

        _context.Clients.Add(client);
        await _context.SaveChangesAsync();
        return client;
    }

    // Registrar un nuevo Admin específicamente
    public async Task<UserAdmin> registerAdminAsync(UserAdmin admin)
    {
        await prepareNewUserAsync(admin);

        _context.Admins.Add(admin);
        await _context.SaveChangesAsync();
        return admin;
    }

    // Comprueba que el correo esté libre y reemplaza la contraseña por su hash
    private async Task prepareNewUserAsync(User user)
    {
        user.email = user.email.Trim();

        if (await _context.Users.AnyAsync(u => u.email == user.email))
        {
            throw new InvalidOperationException("El correo ya está registrado.");
        }

        user.password = _hasher.HashPassword(user, user.password);
    }

    // Devuelve el usuario si el correo y la contraseña son correctos; si no, null
    public async Task<User?> authenticateAsync(string email, string password)
    {
        email = email.Trim();
        var user = await _context.Users.FirstOrDefaultAsync(u => u.email == email);
        if (user == null || !isHashed(user.password))
        {
            return null;
        }

        var result = _hasher.VerifyHashedPassword(user, user.password, password);
        return result == PasswordVerificationResult.Failed ? null : user;
    }

    public async Task<bool> anyAdminAsync()
    {
        return await _context.Admins.AnyAsync();
    }

    // Convierte a hash las contraseñas antiguas guardadas en texto plano
    public async Task<int> hashPlainPasswordsAsync()
    {
        var users = await _context.Users.ToListAsync();
        var pending = users.Where(u => !isHashed(u.password)).ToList();

        foreach (var user in pending)
        {
            user.password = _hasher.HashPassword(user, user.password);
        }

        await _context.SaveChangesAsync();
        return pending.Count;
    }

    // Formato de PasswordHasher (v3): base64 de 61 bytes que empieza por 0x01
    private static bool isHashed(string password)
    {
        var bytes = new byte[61];
        return password.Length == 84
            && Convert.TryFromBase64String(password, bytes, out var length)
            && length == 61
            && bytes[0] == 0x01;
    }

    // Eliminar un usuario. Los clientes con rentas se conservan para no perder el historial
    public async Task<bool> deleteUserAsync(long id)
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
    public async Task<bool> deleteClientAsync(long id)
    {
        var client = await _context.Clients.Include(c => c.rents).FirstOrDefaultAsync(u => u.IdUser == id);
        if (client == null)
        {
            return false;
        }

        if (client.rents.Count > 0){
            return false;
        }

        _context.Clients.Remove(client);
        await _context.SaveChangesAsync();
        return true;
    }

    //Cambiar estado de cliente
    public async Task<bool> changeClientStateAsync(long id, clientState newState)
    {
        var client = await _context.Clients.FindAsync(id);
        if (client == null)
        {
            return false;
        }

        client.state = newState;

        await _context.SaveChangesAsync();
        return true;
    }
}