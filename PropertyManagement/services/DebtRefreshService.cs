namespace PropertyManagement.Services;

using System.Data;
using Microsoft.EntityFrameworkCore;
using PropertyManagement.Data;

// Añade a la deuda las mensualidades nuevas: revisa al arrancar y después cada hora
public class DebtRefreshService : BackgroundService{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DebtRefreshService> _logger;

    public DebtRefreshService(IServiceScopeFactory scopeFactory, ILogger<DebtRefreshService> logger){
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                await RefreshAllAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Se vuelve a intentar en la próxima revisión
                _logger.LogError(ex, "No se pudieron actualizar las deudas.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RefreshAllAsync(CancellationToken stoppingToken)
    {
        List<long> clientIds;
        using (var scope = _scopeFactory.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDBContext>();
            clientIds = await context.Rents.Select(r => r.IdClient).Distinct().ToListAsync(stoppingToken);
        }

        foreach (var clientId in clientIds)
        {
            using var scope = _scopeFactory.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDBContext>();

            await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, stoppingToken);
            await DebtCalculator.UpdateAsync(context, clientId);
            await transaction.CommitAsync(stoppingToken);
        }
    }
}
