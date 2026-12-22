using IshaShutter.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace IshaShutter.Api.Services;

/// <summary>
/// Periodically executes a lightweight PostgreSQL query (SELECT 1) so the connection pool
/// and database compute stay warm between user requests.
/// </summary>
public class DbKeepAliveService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(4);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DbKeepAliveService> _logger;

    public DbKeepAliveService(IServiceScopeFactory scopeFactory, ILogger<DbKeepAliveService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await db.Database.ExecuteSqlRawAsync("SELECT 1", stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Periodic database keepalive ping failed.");
            }
        }
    }
}
