namespace PropertyManagement.Services;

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

    // Obtener los clientes con sus rentas y propiedades
    public async Task<List<UserClient>> GetClientsAsync()
    {
        return await _context.Clients.Include(c => c.Rents).ThenInclude(r => r.Property).ToListAsync();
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

        if (await _context.Users.AnyAsync(u => u.Email == user.Email))
        {
            throw new InvalidOperationException("El correo ya está registrado.");
        }

        user.Password = _hasher.HashPassword(user, user.Password);
    }

    // Devuelve el usuario si el correo y la contraseña son correctos; si no, null
    public async Task<User?> AuthenticateAsync(string email, string password)
    {
        email = email.Trim();
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email);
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

    // Editar los datos de contacto de un cliente y, si se envía, su INE. El correo es también su usuario para iniciar sesión
    public async Task<bool> UpdateClientAsync(UserClient changes)
    {
        var client = await _context.Clients.FindAsync(changes.IdUser);
        if (client == null)
        {
            return false;
        }

        var email = changes.Email.Trim();
        if (await _context.Users.AnyAsync(u => u.Email == email && u.IdUser != client.IdUser))
        {
            throw new InvalidOperationException("El correo ya está registrado.");
        }

        client.Name = changes.Name;
        client.LastNamePaternal = changes.LastNamePaternal;
        client.LastNameMaternal = changes.LastNameMaternal;
        client.PhoneNum = changes.PhoneNum;
        client.Email = email;
        client.IdFrontFile = changes.IdFrontFile ?? client.IdFrontFile;
        client.IdBackFile = changes.IdBackFile ?? client.IdBackFile;

        await _context.SaveChangesAsync();
        return true;
    }

    // Cambiar estado de cliente
    public async Task<bool> ChangeClientStateAsync(long id, ClientState newState)
    {
        var client = await _context.Clients.FindAsync(id);
        if (client == null)
        {
            return false;
        }

        client.State = newState;

        await _context.SaveChangesAsync();
        return true;
    }
}