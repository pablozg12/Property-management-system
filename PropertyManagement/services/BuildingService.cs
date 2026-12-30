namespace PropertyManagement.Services;

using System.Data;
using Microsoft.EntityFrameworkCore;
using PropertyManagement.Data;
using PropertyManagement.Models;

public class BuildingService{
    private readonly ApplicationDBContext _context;

    public BuildingService(ApplicationDBContext context){
        _context = context;
    }

    // Obtener los edificios con su dueño y sus departamentos. Un administrador solo recibe los suyos
    public async Task<List<Building>> GetAllBuildingsAsync(){
        return await _context.Buildings.Include(b => b.Owner).Include(b => b.Apartments).ToListAsync();
    }

    // Buscar un edificio por ID, con sus departamentos
    public async Task<Building?> GetBuildingByIdAsync(long id){
        return await _context.Buildings.Include(b => b.Owner).Include(b => b.Apartments).FirstOrDefaultAsync(b => b.IdBuilding == id);
    }

    // Registrar un edificio. Solo el superadmin puede elegir a otro dueño
    public async Task AddBuildingAsync(Building building){
        EnsureHasName(building);

        if (!_context.SeesAll || building.IdOwner == 0)
        {
            building.IdOwner = _context.CurrentUserId;
        }
        await OwnerTransfer.EnsureOwnerExistsAsync(_context, building.IdOwner);

        _context.Buildings.Add(building);
        await _context.SaveChangesAsync();
    }

    // Editar un edificio. El superadmin también puede pasarlo a otro dueño, con todos sus departamentos;
    // con IdOwner 0 se conserva el actual
    public async Task<bool> UpdateBuildingAsync(Building changes){
        EnsureHasName(changes);

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var building = await _context.Buildings.Include(b => b.Apartments).FirstOrDefaultAsync(b => b.IdBuilding == changes.IdBuilding);
        if (building == null)
        {
            return false;
        }

        building.Name = changes.Name;
        building.Zone = changes.Zone;
        building.Address = changes.Address;
        building.Description = changes.Description;
        building.PhotoPaths = changes.PhotoPaths;

        if (_context.SeesAll && changes.IdOwner != 0 && changes.IdOwner != building.IdOwner)
        {
            await OwnerTransfer.EnsureOwnerExistsAsync(_context, changes.IdOwner);
            await OwnerTransfer.MoveAsync(_context, building.Apartments.ToList(), changes.IdOwner);
            building.IdOwner = changes.IdOwner;
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    // Eliminar un edificio. No puede tener departamentos
    public async Task<bool> DeleteBuildingAsync(long id){
        var building = await _context.Buildings.FindAsync(id);
        if (building == null || await _context.Properties.AnyAsync(p => p.IdBuilding == id))
        {
            return false;
        }

        _context.Buildings.Remove(building);
        await _context.SaveChangesAsync();
        return true;
    }

    private static void EnsureHasName(Building building)
    {
        if (string.IsNullOrWhiteSpace(building.Name))
        {
            throw new InvalidOperationException("El nombre del edificio es obligatorio.");
        }
    }
}
