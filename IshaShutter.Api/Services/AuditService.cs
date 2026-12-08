using IshaShutter.Api.Data;
using IshaShutter.Api.Models;

namespace IshaShutter.Api.Services;

public interface IAuditService
{
    Task LogAsync(string action, string? tableName, string? recordId, string? details, int? userIdOverride = null);
}

public class AuditService : IAuditService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public AuditService(AppDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public Task LogAsync(string action, string? tableName, string? recordId, string? details, int? userIdOverride = null)
    {
        // Audit logging is disabled; keep no-op so no rows are saved to AuditLogs.
        return Task.CompletedTask;
    }
}
